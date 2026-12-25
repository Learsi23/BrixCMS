using BrixCMS.Open.Data.Fields;

namespace BrixCMS.Open.Models
{
    public class SiteSettings
    {
        public NavbarSettings Navbar { get; set; } = new();
        public FooterSettings Footer { get; set; } = new();
    }

    public class NavbarSettings
    {
        /// <summary>Shown in the menu when there is no logo, and in the browser tab.</summary>
        public string SiteName { get; set; } = "";
        public string BackgroundColor { get; set; } = "#ffffff";
        public string TextColor { get; set; } = "#000000";
        public string Logo { get; set; } = "";
        public string LogoAltText { get; set; } = "Logo";
        public string LogoWidth { get; set; } = "150px";
        public string LogoLink { get; set; } = "/";
        public bool IsSticky { get; set; } = true;
        public bool HasShadow { get; set; } = true;
        public string PaddingVertical { get; set; } = "py-3";
        public List<MenuItemConfig> MenuItems { get; set; } = new();
    }

    public class MenuItemConfig
    {
        public string CustomText { get; set; } = "";
        public string CustomUrl { get; set; } = "";
        /// <summary>Always true when added via the admin UI. Kept for backward compat.</summary>
        public bool IsCustomUrl { get; set; } = true;
        public string PageSlug { get; set; } = "";
        public bool OpenInNewTab { get; set; } = false;
        /// <summary>FontAwesome class (e.g. "fab fa-github"). When set, renders an icon instead of text.</summary>
        public string IconClass { get; set; } = "";
        /// <summary>Accessible label for icon-only links.</summary>
        public string IconAriaLabel { get; set; } = "";
    }

    public class FooterSettings
    {
        public string BackgroundColor { get; set; } = "#1a1a1a";
        public string TextColor { get; set; } = "#ffffff";
        public string Logo { get; set; } = "";
        public string LogoAltText { get; set; } = "Logo";
        public string LogoWidth { get; set; } = "150px";
        public string LogoPosition { get; set; } = "left";
        public bool ShowPagesColumn { get; set; } = true;
        public string PagesColumnTitle { get; set; } = "Pages";
        public List<MenuItemConfig> Pages { get; set; } = new();
        public bool ShowSocialMediaColumn { get; set; } = true;
        public string SocialMediaColumnTitle { get; set; } = "Follow us";
        public List<SocialMediaConfig> SocialMedia { get; set; } = new();
        public bool ShowCopyrightRow { get; set; } = true;
        public string CompanyName { get; set; } = "";
        public string CompanyNumber { get; set; } = "";
        public string CopyrightText { get; set; } = "All rights reserved";
        /// <summary>Small "Built with Brix" link under the copyright.</summary>
        public bool ShowBuiltWith { get; set; } = true;
        public bool ShowHorizontalLine { get; set; } = true;
        public string PaddingVertical { get; set; } = "py-6";
        public string ColumnsGap { get; set; } = "gap-8";
    }

    public class SocialMediaConfig
    {
        public string Platform { get; set; } = "";
        public string Url { get; set; } = "";
        public string IconType { get; set; } = "class";
        public string IconClass { get; set; } = "";
    }
}
