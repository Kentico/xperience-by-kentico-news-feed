using System.Net;
using System.Text.Json;

using Kentico.Xperience.Labs.NewsFeed.GraphQL;
using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.Tests;

public class GraphQLFeedSourceTests
{
    private const string FULL_RESPONSE = """
        {
          "data": {
            "dancingGoatFeedItemCollection": {
              "items": [
                {
                  "__typename": "DancingGoatFeedItem",
                  "feedItemTitle": "  Holiday hours  ",
                  "feedItemSummaryHTML": "<p>Open late</p>",
                  "feedItemPublishedDate": "2026-12-01T09:00:00-05:00",
                  "feedItemCTALabel": null,
                  "feedItemCTAURL": null,
                  "feedItemCTAPage": { "items": [ { "_system": { "url": "/en/articles/holiday" } } ] },
                  "feedItemTags": [ { "name": "Cafes", "title": "Cafés" }, { "name": "Events", "title": null } ],
                  "feedItemImage": { "items": [ { "imageFile": { "path": "/getContentAsset/abc/image.jpg" } } ] },
                  "_system": { "id": "8c7e3e33-0000-0000-0000-000000000001", "firstPublished": "2026-11-01T00:00:00Z" }
                },
                {
                  "__typename": "DancingGoatFeedItem",
                  "feedItemTitle": "Minimal",
                  "feedItemCTAPage": { "items": [] },
                  "feedItemImage": { "items": [] },
                  "_system": { "id": "8c7e3e33-0000-0000-0000-000000000002", "firstPublished": "2026-11-02T00:00:00Z" }
                },
                { "__typename": "SomethingElse", "_system": { "id": "x" } }
              ]
            }
          }
        }
        """;

    private static readonly NewsFeedSettings settings = new()
    {
        EndpointUrl = "https://cms.example.com/graphql/channel",
        BearerToken = "secret",
    };

    private static async Task<NewsFeedData> Fetch(StubHttpHandler handler)
    {
        var source = new GraphQLFeedSource(Fixtures.Build(source => Fixtures.FeedItemMapping(source)), "test");
        using var client = new HttpClient(handler);

        return await source.FetchAsync(new NewsFeedSourceContext("test", settings, client), CancellationToken.None);
    }

    [Test]
    public async Task Maps_Full_Response()
    {
        var handler = new StubHttpHandler().Respond(HttpStatusCode.OK, FULL_RESPONSE);

        var feed = await Fetch(handler);
        var first = feed.Items[0];
        var second = feed.Items[1];

        Assert.Multiple(() =>
        {
            Assert.That(feed.Items, Has.Count.EqualTo(2), "unmapped types are skipped");
            Assert.That(first.Id, Is.EqualTo("8c7e3e33-0000-0000-0000-000000000001"));
            Assert.That(first.Heading, Is.EqualTo("Holiday hours"));
            Assert.That(first.DescriptionHtml, Is.EqualTo("<p>Open late</p>"));
            Assert.That(first.PublishedAtUtc, Is.EqualTo(new DateTimeOffset(2026, 12, 1, 14, 0, 0, TimeSpan.Zero)));
            Assert.That(first.CtaUrl, Is.EqualTo("https://cms.example.com/en/articles/holiday"), "falls back to the CTA page URL, resolved against the endpoint");
            Assert.That(first.CtaLabel, Is.EqualTo("Read more"), "default label when the URL has none");
            Assert.That(first.Tags, Is.EqualTo(new[] { "Cafés", "Events" }));
            Assert.That(first.ImageUrl, Is.EqualTo("https://cms.example.com/getContentAsset/abc/image.jpg"));
            Assert.That(second.DescriptionHtml, Is.Empty);
            Assert.That(second.PublishedAtUtc, Is.EqualTo(new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero)), "falls back to firstPublished");
            Assert.That(second.CtaUrl, Is.Null);
            Assert.That(second.CtaLabel, Is.Null);
            Assert.That(second.Tags, Is.Empty);
            Assert.That(second.ImageUrl, Is.Null);
        });
    }

    [Test]
    public async Task Sends_Query_Variables_And_Bearer_Token()
    {
        var handler = new StubHttpHandler().Respond(HttpStatusCode.OK, FULL_RESPONSE);

        await Fetch(handler);

        var (request, body) = handler.Requests.Single();
        using var json = JsonDocument.Parse(body!);
        var variables = json.RootElement.GetProperty("variables");

        Assert.Multiple(() =>
        {
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(request.Headers.Authorization?.ToString(), Is.EqualTo("Bearer secret"));
            Assert.That(json.RootElement.GetProperty("query").GetString(), Does.StartWith("query NewsFeed("));
            Assert.That(variables.GetProperty("v0").GetInt32(), Is.EqualTo(50));
            Assert.That(variables.GetProperty("v1").GetProperty("feedItemPublishedDate").GetString(), Is.EqualTo("DESC"));
        });
    }

    [Test]
    public async Task Missing_Collection_Maps_To_Empty_Feed()
    {
        var handler = new StubHttpHandler().Respond(HttpStatusCode.OK, """{ "data": { "dancingGoatFeedItemCollection": null } }""");

        var feed = await Fetch(handler);

        Assert.That(feed.Items, Is.Empty);
    }

    [Test]
    public async Task GraphQL_Errors_Throw()
    {
        var handler = new StubHttpHandler().Respond(HttpStatusCode.OK, """{ "errors": [ { "message": "Unexpected Execution Error" } ], "data": null }""");

        var ex = await Assert.ThrowsAsync<NewsFeedSourceException>(() => Fetch(handler));

        Assert.That(ex!.Message, Does.Contain("Unexpected Execution Error"));
    }

    [TestCase(HttpStatusCode.Unauthorized, "")]
    [TestCase(HttpStatusCode.InternalServerError, "<html>oops</html>")]
    public async Task Non_Success_Status_Throws(HttpStatusCode status, string body)
    {
        var handler = new StubHttpHandler().Respond(status, body, "text/html");

        var ex = await Assert.ThrowsAsync<NewsFeedSourceException>(() => Fetch(handler));

        Assert.That(ex!.Message, Does.Contain(((int)status).ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Test]
    public async Task Non_Json_Success_Throws()
    {
        var handler = new StubHttpHandler().Respond(HttpStatusCode.OK, "<html/>", "text/html");

        await Assert.ThrowsAsync<NewsFeedSourceException>(() => Fetch(handler));
    }
}
