using Kentico.Xperience.Labs.NewsFeed.GraphQL;
using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.Tests;

public class GraphQLFeedCompilerTests
{
    private static SchemaModel Schema => SchemaModel.Parse(Fixtures.Read("dancinggoat.graphql"));

    [Test]
    public void SchemaModel_Reads_Types_Unions_And_Interface_Implementers()
    {
        var schema = Schema;

        Assert.Multiple(() =>
        {
            Assert.That(schema.Query.Fields.Keys, Is.SupersetOf(new[] { "dancingGoatFeedItem", "dancingGoatFeedItemCollection" }));
            Assert.That(schema.Get("_Union_DancingGoatFeedItem_FeedItemRelatedContent").PossibleTypes,
                Is.EquivalentTo(new[] { "DancingGoatArticlePage", "DancingGoatEvent", "DancingGoatProductCoffee" }));
            Assert.That(schema.Get("IProductFields").PossibleTypes, Does.Contain("DancingGoatProductCoffee"));
            Assert.That(schema.Get("_Sorter").EnumValues, Is.EquivalentTo(new[] { "ASC", "DESC" }));
            Assert.That(schema.Get("DancingGoatFeedItem").Fields["feedItemTags"].Type, Is.EqualTo(new SchemaTypeRef("_Tag", true, "[_Tag!]")));
        });
    }

    [Test]
    public void SchemaModel_Rejects_Invalid_Sdl() =>
        Assert.Throws<NewsFeedMappingException>(() => SchemaModel.Parse("type Query {"));

    [Test]
    public void Compiles_Sample_Mapping_To_Expected_Query()
    {
        var feed = Fixtures.Compile(source => Fixtures.FeedItemMapping(source));

        Assert.Multiple(() =>
        {
            Assert.That(feed.Query, Is.EqualTo(Fixtures.Read("dancinggoat.query.graphql").ReplaceLineEndings("\n")));
            Assert.That(feed.Variables.Select(variable => (variable.Name, variable.Type)), Is.EqualTo(new[]
            {
                ("v0", "Int"),
                ("v1", "_DancingGoatFeedItemSorter"),
            }));
        });
    }

    [Test]
    public void Compiles_Single_Item_Root_With_Union_Items_And_Interface_Mapping()
    {
        var feed = Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItem", args => args.Variable("id", settings => settings.FeedItemId))
            .Feed(f => f.Title("feedItemTitle").Items("feedItemRelatedContent", args => args.Take(5)))
            .Item("DancingGoatArticlePage", item => item.Heading("articleTitle").CtaUrl("_system.url"))
            .Item("IProductFields", item => item.Heading("productFieldName").Tags("productFieldTags")));

        Assert.Multiple(() =>
        {
            Assert.That(feed.Query, Does.Contain("dancingGoatFeedItem(id: $v0)"));
            Assert.That(feed.Query, Does.Contain("feedItemRelatedContent(take: $v1)"));
            Assert.That(feed.Query, Does.Contain("... on DancingGoatArticlePage {"));
            Assert.That(feed.Query, Does.Contain("... on IProductFields {"));
            Assert.That(feed.Variables[0].Type, Is.EqualTo("UUID"));
            Assert.That(feed.Items.Select(item => item.TypeName), Is.EqualTo(new[] { "DancingGoatArticlePage", "IProductFields" }));
            Assert.That(feed.Items[1].MatchTypes, Is.EquivalentTo(new[] { "DancingGoatProductCoffee" }));
        });
    }

    [Test]
    public void Value_Path_Through_Items_Field_Reads_Its_Own_Alias()
    {
        var feed = Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItem", args => args.Variable("id", settings => settings.FeedItemId))
            .Feed(f => f.Title("feedItemRelatedContent.articleTitle").Items("feedItemRelatedContent", args => args.Skip(1)))
            .Item("DancingGoatArticlePage", item => item.Heading("articleTitle")));

        string titleKey = feed.Title!.Steps[1].Key;

        Assert.Multiple(() =>
        {
            Assert.That(titleKey, Is.Not.EqualTo("feedItemRelatedContent"), "the title selection has no skip, so it is aliased");
            Assert.That(feed.Query, Does.Contain($"{titleKey}: feedItemRelatedContent {{"));
        });
    }

    [Test]
    public void Union_Path_Keeps_Only_Members_That_Resolve()
    {
        var feed = Fixtures.Compile(source => Fixtures.FeedItemMapping(source));

        // feedItemCTAPage is a union of page types: every one has _system.url
        Assert.That(feed.Query, Does.Contain("... on DancingGoatArticlePage {"));
    }

    [TestCase("feedItemTitel", "type 'DancingGoatFeedItem' has no field 'feedItemTitel'. Closest: feedItemTitle")]
    [TestCase("feedItemImage", "returns 'DancingGoatImage', an object. Map one of its fields")]
    [TestCase("feedItemTitle.name", "returns 'String', which has no field 'name'")]
    [TestCase("feedItemCTAPage._system.urll", "type '_WebPageSystem' has no field 'urll'. Closest: url")]
    [TestCase("feedItemCTAPage.articleTitle.x", "returns 'String', which has no field 'x'")]
    [TestCase("feedItemCTAPage.noSuchField", "no type in '_Union_DancingGoatFeedItem_FeedItemCTAPage' has a field 'noSuchField'")]
    public void Rejects_Bad_Item_Paths_With_Suggestions(string path, string expected)
    {
        var ex = Assert.Throws<NewsFeedMappingException>(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItemCollection")
            .Item("DancingGoatFeedItem", item => item.Heading(path)), "news"));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Message, Does.StartWith("News feed 'news': Item('DancingGoatFeedItem').Heading"));
            Assert.That(ex.Message, Does.Contain(expected));
        });
    }

    [Test]
    public void Rejects_Unknown_Root_With_Suggestions()
    {
        var ex = Assert.Throws<NewsFeedMappingException>(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItems")
            .Item("DancingGoatFeedItem", item => item.Heading("feedItemTitle"))));

        Assert.That(ex!.Message, Does.Contain("Closest: dancingGoatFeedItem, dancingGoatFeedItemCollection"));
    }

    [Test]
    public void Rejects_Item_Type_That_Is_Not_An_Item()
    {
        var ex = Assert.Throws<NewsFeedMappingException>(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItemCollection")
            .Item("DancingGoatEvent", item => item.Heading("eventTitle"))));

        Assert.That(ex!.Message, Does.Contain("the items are 'DancingGoatFeedItem', and 'DancingGoatEvent' is not one of their types"));
    }

    [Test]
    public void Rejects_Feed_Settings_On_Collection_Root() =>
        Assert.Throws<NewsFeedMappingException>(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItemCollection")
            .Feed(f => f.Title("feedItemTitle"))
            .Item("DancingGoatFeedItem", item => item.Heading("feedItemTitle"))));

    [Test]
    public void Rejects_Single_Item_Root_Without_Items_Path() =>
        Assert.Throws<NewsFeedMappingException>(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItem")
            .Item("DancingGoatFeedItem", item => item.Heading("feedItemTitle"))));

    [TestCase("feedItemPublishDate", "input type '_DancingGoatFeedItemSorter' has no field 'feedItemPublishDate'. Closest: feedItemPublishedDate")]
    [TestCase("_system.created", "input type '_SystemFieldsSorter' has no field 'created'")]
    public void Rejects_Bad_Sort_Fields(string field, string expected)
    {
        var ex = Assert.Throws<NewsFeedMappingException>(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItemCollection", args => args.Sort(field))
            .Item("DancingGoatFeedItem", item => item.Heading("feedItemTitle"))));

        Assert.That(ex!.Message, Does.Contain(expected));
    }

    [Test]
    public void Accepts_Valid_Where_And_Rejects_Unknown_Argument()
    {
        Assert.DoesNotThrow(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItemCollection", args => args.Where(new { feedItemPublishedDate = new { gte = "2026-01-01T00:00:00Z" } }))
            .Item("DancingGoatFeedItem", item => item.Heading("feedItemTitle"))));

        var ex = Assert.Throws<NewsFeedMappingException>(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, Fixtures.SchemaResource)
            .Root("dancingGoatFeedItemCollection", args => args.Value("limit", 5))
            .Item("DancingGoatFeedItem", item => item.Heading("feedItemTitle"))));

        Assert.That(ex!.Message, Does.Contain("has no argument 'limit'"));
    }

    [Test]
    public void Rejects_Missing_Schema_Resource()
    {
        var ex = Assert.Throws<NewsFeedMappingException>(() => Fixtures.Compile(source => source
            .Schema(Fixtures.Assembly, "Fixtures.missing.graphql")
            .Root("dancingGoatFeedItemCollection")
            .Item("DancingGoatFeedItem", item => item.Heading("feedItemTitle"))));

        Assert.That(ex!.Message, Does.Contain("Fixtures.dancinggoat.graphql"));
    }

    [TestCase("kitten", "sitting", 3)]
    [TestCase("", "abc", 3)]
    [TestCase("same", "same", 0)]
    public void Levenshtein_Distance(string a, string b, int expected) =>
        Assert.That(GraphQLFeedCompiler.Levenshtein(a, b), Is.EqualTo(expected));
}
