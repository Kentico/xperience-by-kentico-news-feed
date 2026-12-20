using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.NewsFeed.Admin;

[assembly: CMS.RegisterModule(typeof(NewsFeedAdminModule))]

namespace Kentico.Xperience.Labs.NewsFeed.Admin;

// Registers only the admin client module. The site registers the News Feed application itself
// (a UIApplication attribute with NewsFeedTemplatePage), so it controls the name, category, and icon.
internal class NewsFeedAdminModule : AdminModule
{
    public NewsFeedAdminModule()
        : base("Kentico.Xperience.Labs.NewsFeed.Admin")
    {
    }

    protected override void OnInit()
    {
        base.OnInit();

        // Makes the module accessible to the admin UI
        // Must match AdminOrgName/ProjectName in the .csproj and orgName/projectName in Client/webpack.config.js
        RegisterClientModule("kentico", "xperience-labs-news-feed-admin");
    }
}
