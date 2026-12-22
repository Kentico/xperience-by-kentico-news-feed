using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.Tests;

public class NewsFeedContentSanitizerTests
{
    [Test]
    public void SanitizeHtml_Removes_Scripts_And_Event_Handlers()
    {
        string result = NewsFeedContentSanitizer.SanitizeHtml(
            "<p onclick=\"alert(1)\">Hi</p><script>alert(2)</script><img src=\"x\" onerror=\"alert(3)\">");

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Contain("<p>Hi</p>"));
            Assert.That(result, Does.Not.Contain("script"));
            Assert.That(result, Does.Not.Contain("onclick"));
            Assert.That(result, Does.Not.Contain("onerror"));
        });
    }

    [Test]
    public void SanitizeHtml_Removes_Style_Class_And_Forms()
    {
        string result = NewsFeedContentSanitizer.SanitizeHtml(
            "<div class=\"fixed inset-0\" style=\"position:fixed\" id=\"x\">A</div><form><input name=\"p\"></form>");

        Assert.That(result, Is.EqualTo("<div>A</div>"));
    }

    [Test]
    public void SanitizeHtml_Removes_Name_Attributes() =>
        Assert.That(NewsFeedContentSanitizer.SanitizeHtml("<img name=\"querySelector\" src=\"https://example.com/a.png\">"),
            Does.Not.Contain("name="));

    [Test]
    public void SanitizeHtml_Removes_JavaScript_Links_And_Opens_Others_In_New_Tab()
    {
        string result = NewsFeedContentSanitizer.SanitizeHtml(
            "<a href=\"javascript:alert(1)\">bad</a><a href=\"https://example.com/\">good</a>");

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Not.Contain("javascript"));
            Assert.That(result, Does.Contain("<a href=\"https://example.com/\" target=\"_blank\" rel=\"noopener noreferrer\">good</a>"));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("javascript:alert(1)")]
    [TestCase("data:text/html,<script>alert(1)</script>")]
    [TestCase("/relative/path")]
    [TestCase("ftp://example.com/file")]
    public void SanitizeUrl_Rejects_Non_Http_Urls(string? url) =>
        Assert.That(NewsFeedContentSanitizer.SanitizeUrl(url), Is.Null);

    [TestCase("https://example.com/a?b=c", "https://example.com/a?b=c")]
    [TestCase(" http://example.com ", "http://example.com/")]
    public void SanitizeUrl_Keeps_Http_Urls(string url, string expected) =>
        Assert.That(NewsFeedContentSanitizer.SanitizeUrl(url), Is.EqualTo(expected));

    [Test]
    public void Sanitize_Drops_Cta_Label_When_Url_Is_Rejected()
    {
        var item = new NewsFeedItemData("1", "H", "<p>D</p>", null) { CtaLabel = "Go", CtaUrl = "javascript:alert(1)" };

        var result = NewsFeedContentSanitizer.Sanitize(item);

        Assert.Multiple(() =>
        {
            Assert.That(result.CtaUrl, Is.Null);
            Assert.That(result.CtaLabel, Is.Null);
            Assert.That(result.DescriptionHtml, Is.EqualTo("<p>D</p>"));
        });
    }
}
