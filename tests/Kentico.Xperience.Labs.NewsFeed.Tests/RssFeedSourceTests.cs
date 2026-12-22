using Kentico.Xperience.Labs.NewsFeed.Rss;
using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.Tests;

public class RssFeedSourceTests
{
    private static Task<NewsFeedData> Parse(string fixture) =>
        RssFeedSource.ParseAsync(Fixtures.Open(fixture), "Read more", CancellationToken.None);

    [Test]
    public async Task Parses_Docs_Security_Feed_With_Padded_CData()
    {
        var feed = await Parse("xbyk-security.xml");
        var first = feed.Items[0];

        Assert.Multiple(() =>
        {
            Assert.That(feed.Title, Is.EqualTo("Xperience by Kentico - Security updates"));
            Assert.That(feed.Description, Is.EqualTo("Notifications about security updates for Xperience by Kentico."));
            Assert.That(feed.Items, Has.Count.EqualTo(2));
            Assert.That(first.Id, Is.EqualTo("https://docs.kentico.com/x/security_advisory_2026-12-17_xp"));
            Assert.That(first.Heading, Is.EqualTo("Security advisory (December 17, 2026)"));
            Assert.That(first.DescriptionHtml, Does.StartWith("<p>A new Security Advisory"));
            Assert.That(first.CtaUrl, Is.EqualTo("https://docs.kentico.com/changelog/security-advisories/security-advisory-2026-12-17"));
            Assert.That(first.CtaLabel, Is.EqualTo("Read more"));
            Assert.That(first.PublishedAtUtc, Is.EqualTo(new DateTimeOffset(2026, 12, 17, 14, 0, 0, TimeSpan.Zero)));
        });
    }

    [Test]
    public async Task Uses_Link_As_Id_When_Guid_Is_Missing()
    {
        var feed = await Parse("xbyk-releases.xml");

        Assert.That(feed.Items.Select(item => item.Id), Is.EqualTo(new[]
        {
            "https://docs.kentico.com/changelog#hotfix-december-17-2026",
            "https://docs.kentico.com/changelog#saas-update-december-17-2026",
        }));
    }

    [Test]
    public async Task Parses_Community_Blog_With_Bom_Z_Dates_And_Categories()
    {
        var feed = await Parse("community-blog.xml");
        var first = feed.Items[0];

        Assert.Multiple(() =>
        {
            Assert.That(feed.Title, Is.EqualTo("Kentico Community Blog"));
            Assert.That(first.Id, Is.EqualTo("f743ecb2ed3544bfa1a0d8921e90ceb6"));
            Assert.That(first.Tags, Is.EqualTo(new[] { "Announcement" }));
            Assert.That(first.PublishedAtUtc, Is.EqualTo(new DateTimeOffset(2026, 12, 2, 7, 0, 0, TimeSpan.Zero)));
        });
    }

    [Test]
    public async Task Parses_Atom()
    {
        var feed = await Parse("atom.xml");

        Assert.Multiple(() =>
        {
            Assert.That(feed.Title, Is.EqualTo("Example Atom feed"));
            Assert.That(feed.Description, Is.EqualTo("Atom subtitle"));
            Assert.That(feed.Items[0].Id, Is.EqualTo("urn:uuid:1"));
            Assert.That(feed.Items[0].CtaUrl, Is.EqualTo("https://example.com/entries/1"));
            Assert.That(feed.Items[0].PublishedAtUtc, Is.EqualTo(new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero)));
            Assert.That(feed.Items[0].Tags, Is.EqualTo(new[] { "News" }));
            Assert.That(feed.Items[0].DescriptionHtml, Is.EqualTo("First summary: a &lt;b&gt; tag"), "plain text is encoded");
            Assert.That(feed.Items[1].DescriptionHtml, Is.EqualTo("<p>Second content</p>"));
            Assert.That(feed.Items[1].PublishedAtUtc, Is.EqualTo(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero)));
            Assert.That(feed.Items[1].Tags, Is.EqualTo(new[] { "tips" }));
            Assert.That(feed.Items[2].DescriptionHtml, Does.Contain("<p>One</p>").And.Contain(">Two <a href=\"https://example.com\">link</a></p>"), "xhtml keeps its markup");
        });
    }

    [Test]
    public async Task Item_Without_Guid_Or_Link_Gets_Hash_Id_And_No_Cta()
    {
        var feed = await Parse("no-guid-or-link.xml");
        var item = feed.Items[0];

        Assert.Multiple(() =>
        {
            Assert.That(item.Heading, Is.EqualTo("Padded title"));
            Assert.That(item.Id, Has.Length.EqualTo(32));
            Assert.That(item.CtaUrl, Is.Null);
            Assert.That(item.CtaLabel, Is.Null);
            Assert.That(item.PublishedAtUtc, Is.Null);
        });
    }

    [TestCase("broken.xml")]
    [TestCase("dtd.xml")]
    public async Task Rejects_Invalid_Xml_And_Dtds(string fixture) =>
        await Assert.ThrowsAsync<NewsFeedSourceException>(() => Parse(fixture));

    [TestCase("Wed, 02 Dec 2026 07:00:00 Z", "2026-12-02T07:00:00Z")]
    [TestCase("Thu, 17 Dec 2026 14:00:00 GMT", "2026-12-17T14:00:00Z")]
    [TestCase("17 Dec 2026 14:00 +0100", "2026-12-17T13:00:00Z")]
    [TestCase("Thu, 17 Dec 26 09:00:00 EST", "2026-12-17T14:00:00Z")]
    [TestCase("2026-12-17T14:00:00+02:00", "2026-12-17T12:00:00Z")]
    public void ParseDate_Handles_Rfc822_Variants(string text, string expected) =>
        Assert.That(RssFeedSource.ParseDate(text), Is.EqualTo(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)));

    [TestCase("not a date")]
    [TestCase("")]
    [TestCase(null)]
    public void ParseDate_Returns_Null_For_Unparseable(string? text) =>
        Assert.That(RssFeedSource.ParseDate(text), Is.Null);
}
