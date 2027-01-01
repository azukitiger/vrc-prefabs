const config = {
  title: "VAP (VRC Azuki Pack)",
  tagline: "Prefabs, components and tools for VRChat avatars",
  favicon: "img/favicon.ico",
  url: "https://azukitiger.github.io",
  baseUrl: "/vrc-prefabs/docs/",
  organizationName: "azukitiger",
  projectName: "vrc-prefabs",
  trailingSlash: false,
  onBrokenLinks: "throw",
  markdown: {
    format: "detect",
    hooks: {
      onBrokenMarkdownLinks: "throw",
    },
  },
  i18n: {
    defaultLocale: "en",
    locales: ["en"],
  },
  presets: [
    [
      "classic",
      {
        docs: {
          routeBasePath: "/",
          sidebarPath: "./sidebars.js",
          editUrl: "https://github.com/azukitiger/vrc-prefabs/edit/main/Docs/",
          remarkPlugins: [require("./src/typePills")],
        },
        blog: false,
        pages: false,
        theme: {
          customCss: "./src/css/custom.css",
        },
      },
    ],
  ],
  themes: [
    [
      "@easyops-cn/docusaurus-search-local",
      {
        hashed: true,
        docsRouteBasePath: "/",
        indexBlog: false,
        indexPages: false,
        highlightSearchTermsOnTargetPage: true,
      },
    ],
  ],
  clientModules: ["./src/anchors.js"],
  themeConfig: {
    colorMode: {
      defaultMode: "dark",
      respectPrefersColorScheme: false,
    },
    navbar: {
      logo: {
        alt: "VAP (VRC Azuki Pack)",
        src: "img/banner.png",
      },
      items: [
        {
          href: "https://azukitiger.github.io/vrc-prefabs/",
          label: "Add to VCC",
          position: "right",
        },
        {
          href: "https://github.com/azukitiger/vrc-prefabs",
          label: "GitHub",
          position: "right",
        },
      ],
    },
    footer: {
      style: "dark",
      copyright: "VAP by Azuki",
    },
  },
};

module.exports = config;
