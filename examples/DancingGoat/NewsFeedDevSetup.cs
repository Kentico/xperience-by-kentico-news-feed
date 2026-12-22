#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using CMS.ContentEngine;
using CMS.DataEngine;
using CMS.Headless;
using CMS.Headless.Internal;
using CMS.Membership;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace DancingGoat;

/// <summary>
/// Local development and CI endpoints that prepare the news feed sample data:
/// <list type="bullet">
/// <item><c>POST /dev/news-feed/keys</c> makes the headless API keys in <c>KenticoLabsNewsFeed:Feeds</c> valid
/// for the current database. Xperience stores only a SHA-256 hash of each key and the CI repository does not
/// hold keys, so a restored database has none.</item>
/// <item><c>POST /dev/news-feed/seed</c> creates the sample feed items in the feed channels. Continuous
/// Integration writes them to the CI repository. The Management API cannot create headless items, so this
/// uses Xperience's internal headless item API.</item>
/// </list>
/// Without <c>?replace=true</c> on the seed, both only add what is missing. They are mapped only in the Development and CI environments, and answer only loopback requests that send the <c>X-News-Feed-Dev-Setup</c> header (blocks cross-site requests from pages in the developer's browser).
/// </summary>
public static class NewsFeedDevSetup
{
    private const string ADMIN_USER_NAME = "administrator";
    private const string LANGUAGE_NAME = "en";
    private const string FEEDS_SECTION = "KenticoLabsNewsFeed:Feeds";

    /// <summary>
    /// Header every request must send. A cross-site page cannot add a custom header without a CORS preflight,
    /// which this site does not allow, so a page the developer opens cannot call the endpoints.
    /// </summary>
    public const string REQUIRED_HEADER = "X-News-Feed-Dev-Setup";


    /// <summary>
    /// Maps the endpoints in the Development and CI environments.
    /// </summary>
    /// <param name="app">The web application.</param>
    public static void MapNewsFeedDevSetup(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("CI"))
        {
            return;
        }

        var group = app.MapGroup("/dev/news-feed")
            .AddEndpointFilter(async (context, next) =>
                context.HttpContext.Connection.RemoteIpAddress is { } ip && System.Net.IPAddress.IsLoopback(ip)
                    && context.HttpContext.Request.Headers.ContainsKey(REQUIRED_HEADER)
                    ? await next(context)
                    : Results.NotFound());

        group.MapPost("/keys", (IConfiguration configuration, IHeadlessTokenManagerFactory tokenManagerFactory,
            IInfoProvider<HeadlessChannelInfo> channels, IInfoProvider<HeadlessTokenInfo> tokens, IInfoProvider<UserInfo> users,
            CancellationToken cancellationToken) =>
            EnsureKeys(configuration, tokenManagerFactory, channels, tokens, users, cancellationToken));

        group.MapPost("/seed", (IHeadlessItemManagerFactory itemManagerFactory, IInfoProvider<ChannelInfo> channels,
            IInfoProvider<HeadlessChannelInfo> headlessChannels, IInfoProvider<HeadlessItemInfo> headlessItems,
            IInfoProvider<TagInfo> tags, IInfoProvider<UserInfo> users, bool replace = false, CancellationToken cancellationToken = default) =>
            Seed(itemManagerFactory, channels, headlessChannels, headlessItems, tags, users, replace, cancellationToken));
    }


    private static async Task<IResult> EnsureKeys(IConfiguration configuration, IHeadlessTokenManagerFactory tokenManagerFactory,
        IInfoProvider<HeadlessChannelInfo> channels, IInfoProvider<HeadlessTokenInfo> tokens, IInfoProvider<UserInfo> users,
        CancellationToken cancellationToken)
    {
        var manager = tokenManagerFactory.Create(GetAdminUserId(users));
        var results = new Dictionary<string, string>();

        foreach (var feed in configuration.GetSection(FEEDS_SECTION).GetChildren())
        {
            string? endpointUrl = feed["EndpointUrl"];
            string? key = feed["BearerToken"];
            if (string.IsNullOrEmpty(endpointUrl) || string.IsNullOrEmpty(key)
                || !Guid.TryParse(endpointUrl.TrimEnd('/').Split('/')[^1], out var channelGuid))
            {
                results[feed.Key] = "skipped: no endpoint or key";
                continue;
            }

            var channel = channels.Get().WhereEquals(nameof(HeadlessChannelInfo.HeadlessChannelGUID), channelGuid).TopN(1).FirstOrDefault();
            if (channel is null)
            {
                results[feed.Key] = "skipped: headless channel not found";
                continue;
            }

            string hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
            bool exists = tokens.Get()
                .WhereEquals(nameof(HeadlessTokenInfo.HeadlessTokenHeadlessChannelID), channel.HeadlessChannelID)
                .WhereEquals(nameof(HeadlessTokenInfo.HeadlessTokenHash), hash)
                .Any();
            if (exists)
            {
                results[feed.Key] = "exists";
                continue;
            }

            int tokenId = manager.Create(new CreateHeadlessTokenParameters("News feed sample (dev)", channel.HeadlessChannelID, true,
                HeadlessTokenAccessType.Draft));
            var token = await manager.Get(tokenId, cancellationToken);
            token.HeadlessTokenHash = hash;
            await manager.Update(token, cancellationToken);
            results[feed.Key] = "created";
        }

        return Results.Ok(results);
    }


    private static async Task<IResult> Seed(IHeadlessItemManagerFactory itemManagerFactory, IInfoProvider<ChannelInfo> channels,
        IInfoProvider<HeadlessChannelInfo> headlessChannels, IInfoProvider<HeadlessItemInfo> headlessItems,
        IInfoProvider<TagInfo> tags, IInfoProvider<UserInfo> users, bool replace, CancellationToken cancellationToken)
    {
        int userId = GetAdminUserId(users);
        var results = new Dictionary<string, string>();

        foreach (var group in SampleItems.GroupBy(item => item.Channel))
        {
            var channel = channels.Get().WhereEquals(nameof(ChannelInfo.ChannelName), group.Key).TopN(1).FirstOrDefault();
            HeadlessChannelInfo? headlessChannel = null;
            if (channel is not null)
            {
                headlessChannel = headlessChannels.Get().WhereEquals(nameof(HeadlessChannelInfo.HeadlessChannelChannelID), channel.ChannelID).TopN(1).FirstOrDefault();
            }

            if (headlessChannel is null)
            {
                results[group.Key] = "skipped: headless channel not found";
                continue;
            }

            var manager = itemManagerFactory.Create(headlessChannel.HeadlessChannelID, userId);

            foreach (var item in group)
            {
                var existing = headlessItems.Get().WhereEquals(nameof(HeadlessItemInfo.HeadlessItemName), item.Name).TopN(1).FirstOrDefault();
                if (existing is not null && !replace)
                {
                    results[item.Name] = "exists";
                    continue;
                }

                if (existing is not null)
                {
                    await manager.Delete(new DeleteHeadlessItemParameters(existing.HeadlessItemID, LANGUAGE_NAME) { Permanently = true }, cancellationToken);
                }

                var parameters = new CreateHeadlessItemParameters(item.Name, item.Title, LANGUAGE_NAME,
                    new ContentItemParameters("DancingGoat.FeedItem", ToData(item, tags)))
                {
                    VersionStatus = VersionStatus.Published,
                };

                await manager.Create(parameters, cancellationToken);
                results[item.Name] = existing is null ? "created" : "replaced";
            }
        }

        return Results.Ok(results);
    }


    private static ContentItemData ToData(SampleItem item, IInfoProvider<TagInfo> tags)
    {
        var data = new ContentItemData();
        data.SetValue("FeedItemTitle", item.Title);
        data.SetValue("FeedItemSummaryHTML", item.SummaryHtml);

        if (item.PublishedDate is { } date)
        {
            data.SetValue("FeedItemPublishedDate", date);
        }

        if (item.Tags.Length > 0)
        {
            data.SetValue("FeedItemTags", tags.Get()
                .WhereIn(nameof(TagInfo.TagName), item.Tags)
                .Select(tag => new TagReference { Identifier = tag.TagGUID })
                .ToList());
        }

        if (item.Image is { } image)
        {
            data.SetValue("FeedItemImage", References(image));
        }

        if (item.CtaLabel is not null)
        {
            data.SetValue("FeedItemCTALabel", item.CtaLabel);
        }

        if (item.CtaPage is { } page)
        {
            data.SetValue("FeedItemCTAPage", References(page));
        }

        if (item.CtaUrl is not null)
        {
            data.SetValue("FeedItemCTAURL", item.CtaUrl);
        }

        if (item.Related.Length > 0)
        {
            data.SetValue("FeedItemRelatedContent", References(item.Related));
        }

        return data;
    }


    private static List<ContentItemReference> References(params Guid[] identifiers) =>
        identifiers.Select(identifier => new ContentItemReference { Identifier = identifier }).ToList();


    private static int GetAdminUserId(IInfoProvider<UserInfo> users) =>
        users.Get().WhereEquals(nameof(UserInfo.UserName), ADMIN_USER_NAME).TopN(1).FirstOrDefault()?.UserID
            ?? throw new InvalidOperationException($"User '{ADMIN_USER_NAME}' not found.");


    private sealed record SampleItem(string Channel, string Name, string Title, string SummaryHtml, DateTime? PublishedDate,
        string[] Tags, Guid? Image = null, string? CtaLabel = null, Guid? CtaPage = null, string? CtaUrl = null, Guid[]? RelatedItems = null)
    {
        public Guid[] Related => RelatedItems ?? [];
    }


    private static class Items
    {
        // DancingGoat.Image
        public static readonly Guid AeroPressImage = new("1f81e4f8-5b31-4052-991f-b44aff87d5f7");
        public static readonly Guid AeroPressFiltersImage = new("513288c1-d136-495c-adb6-9e602583cf4f");
        public static readonly Guid GrinderImage = new("7ab2f28d-752d-4289-a5d3-746f6e60de1f");
        public static readonly Guid Article1Image = new("b8117d96-dfb3-474d-ad27-c3b0d3bd26db");
        public static readonly Guid Article3Image = new("dbc6030d-fc1c-4fb9-84f3-3a35b3fe3f02");
        public static readonly Guid DonateImage = new("637bfdc9-b1f9-4015-8268-459c6b2d5f23");

        // DancingGoat.ArticlePage
        public static readonly Guid CoffeeBeveragesExplained = new("9707bd21-cec6-49af-9681-e9cd6d826ffb");
        public static readonly Guid CoffeeProcessingTechniques = new("69a5c969-8e18-4b57-a9cd-7ce089d0d059");
        public static readonly Guid DonateWithUs = new("294d6b5d-46fd-4c7a-b0b6-99af3472b468");
        public static readonly Guid OnRoasts = new("d5d28908-d403-4f6d-ab5a-d7758b43dbf2");
        public static readonly Guid OriginsOfArabicaBourbon = new("8b874690-2b06-4bf5-b363-8138de08fdfb");
        public static readonly Guid WhichBrewingFitsYou = new("b69db6f4-355b-4e5a-917b-541fba602213");

        // DancingGoat.Event
        public static readonly Guid BrewYourBusiness = new("044fb867-f470-490d-af82-6779ae5d1fd5");
        public static readonly Guid ConnectTheCoffee = new("fdc85786-40ce-4c4b-9fb8-1b615a621a49");
        public static readonly Guid LiveCoffeeQa = new("70b5147b-e567-49ad-a3ff-dce8b07c97e9");
        public static readonly Guid FirstCupping = new("2b039eb6-312f-4008-8c4f-3d340d87532c");
        public static readonly Guid ArtOfCupping = new("febf0de7-f6d2-49c2-96ae-983c63ad8bad");

        // DancingGoat.ProductCoffee
        public static readonly Guid BrazilNaturalBarraGrande = new("e4221260-983d-41b3-9589-06ea73c2bfb1");
        public static readonly Guid ColombiaCarlosImbachi = new("d58c0fea-a530-46b7-a552-0bea6960025e");
        public static readonly Guid KenyaGakuyuni = new("f284c286-b6d7-48b8-8241-72f27555f31e");
        public static readonly Guid EthiopiaYirgacheffeDecaf = new("83d7e1e9-bafb-4eba-820e-33be30538aa1");
    }


    /// <summary>Sample items. Some have no date, tags, image, or call to action, or a call to action with only a page or only a URL.</summary>
    private static readonly SampleItem[] SampleItems =
    [
        new("NewsFeed", "FeedNewsHolidayHours", "Holiday hours at our cafés",
            "<p>Our cafés close early on December 24 and stay closed on December 25. Our holiday coffees are in the cafés until then.</p>",
            new DateTime(2026, 12, 15, 9, 0, 0, DateTimeKind.Utc), ["Cafes"],
            RelatedItems: [Items.KenyaGakuyuni, Items.EthiopiaYirgacheffeDecaf]),
        new("NewsFeed", "FeedNewsDirectTrade", "Every bean, traded directly",
            "<p>All coffees we roast now come from farms we buy from directly. Read how processing shapes the cup.</p>",
            new DateTime(2026, 11, 20, 14, 0, 0, DateTimeKind.Utc), ["Sustainability", "FeedCoffee"], Items.Article3Image,
            "How coffee is processed", Items.CoffeeProcessingTechniques),
        new("NewsFeed", "FeedNewsDonations", "Donations doubled this winter",
            "<p>Until the end of January, we match every donation made in our cafés.</p>",
            null, ["Sustainability"], Items.DonateImage, "Donate", Items.DonateWithUs),

        new("EventsFeed", "FeedEventsCuppingWorkshop", "Cupping workshop in Boston",
            "<p>Learn to taste coffee like a roaster. Seats are limited to twelve people.</p>",
            new DateTime(2026, 12, 10, 16, 0, 0, DateTimeKind.Utc), ["Events", "FeedCoffee"], Items.Article1Image,
            "About roasts", Items.OnRoasts, RelatedItems: [Items.ArtOfCupping, Items.ColombiaCarlosImbachi]),
        new("EventsFeed", "FeedEventsLiveQa", "Live coffee Q&A",
            "<p>Ask our head roaster anything, live from the Chicago café.</p>",
            new DateTime(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc), ["Events"],
            RelatedItems: [Items.LiveCoffeeQa]),
        new("EventsFeed", "FeedEventsBusinessBrewing", "Brewing for your business",
            "<p>A session for offices and restaurants that want better coffee, with a <a href=\"https://en.wikipedia.org/wiki/Coffee_cupping\">cupping</a> at the end.</p>",
            new DateTime(2026, 10, 30, 15, 0, 0, DateTimeKind.Utc), ["Events", "Brewing"], CtaLabel: "Event details",
            CtaUrl: "https://en.wikipedia.org/wiki/Coffee_cupping", RelatedItems: [Items.BrewYourBusiness]),
        new("EventsFeed", "FeedEventsFirstCupping", "Our first public cupping",
            "<p>Thanks to everyone who joined. Photos and notes from the evening are up.</p>",
            null, ["Events"], RelatedItems: [Items.FirstCupping, Items.ConnectTheCoffee]),

        new("ProductUpdatesFeed", "FeedProductsAeroPress", "AeroPress back in stock",
            "<p>The AeroPress is back, along with a bundle that includes a year of filters.</p>",
            new DateTime(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc), ["Equipment", "Brewing"], Items.AeroPressImage,
            "Which brewing fits you", Items.WhichBrewingFitsYou),
        new("ProductUpdatesFeed", "FeedProductsFilters", "New paper filters",
            "<p>Our AeroPress filters now come in packs of 350.</p>",
            new DateTime(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc), ["Equipment"], Items.AeroPressFiltersImage),
        new("ProductUpdatesFeed", "FeedProductsBourbon", "New coffee: Bourbon from Rwanda",
            "<p>Sweet, with red fruit and a long finish. Learn where Bourbon comes from.</p>",
            new DateTime(2026, 11, 12, 8, 0, 0, DateTimeKind.Utc), ["FeedCoffee"], Items.Article3Image,
            "About Bourbon", Items.OriginsOfArabicaBourbon, RelatedItems: [Items.OriginsOfArabicaBourbon, Items.BrazilNaturalBarraGrande]),
        new("ProductUpdatesFeed", "FeedProductsGrinderService", "Grinder service plans",
            "<p>Every grinder bought from us now includes a year of service.</p>",
            new DateTime(2026, 10, 5, 8, 0, 0, DateTimeKind.Utc), ["Equipment"], Items.GrinderImage,
            "Coffee beverages explained", Items.CoffeeBeveragesExplained),
        new("ProductUpdatesFeed", "FeedProductsPriceChange", "Price changes in January",
            "<p>Some coffee prices change on January 1. Subscriptions keep their current price for three months.</p>",
            null, []),
    ];
}
