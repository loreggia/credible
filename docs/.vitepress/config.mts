import { copyFileSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import { defineConfig } from "vitepress";

const repoRoot = fileURLToPath(new URL("../../", import.meta.url));
const repoUrl = "https://github.com/loreggia/credible";

// The site is served from GitHub Pages at its own domain, https://credible.lloreggia.ch/ (the custom domain is set in
// the repository's Pages settings, as the site is deployed by a workflow)
const base = "/";

// The install scripts are served at <site>/install.sh and <site>/install.ps1 (scripts/install is their only copy)
const installScripts = ["install.sh", "install.ps1"];

/** The Credible brand from the UI's brand.json (the ramp and the fonts) as VitePress's theme variables. */
function brandCss(): string {
  const { brand, fonts } = JSON.parse(
    readFileSync(join(repoRoot, "src/Credible.Server.UI/branding/brand.json"), "utf8"),
  ) as { brand: Record<string, string>; fonts: Record<string, string> };

  const soft = (hex: string, alpha: number) => {
    const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
    return `rgba(${r}, ${g}, ${b}, ${alpha})`;
  };

  // brand-1: text and links, brand-2: hover, brand-3: the background of buttons (white text on it keeps 4.5:1).
  // In the dark theme brand text is step 110, as darkOverrides in brand.json does for the UI.
  return `
:root {
  --vp-c-brand-1: ${brand["70"]};
  --vp-c-brand-2: ${brand["90"]};
  --vp-c-brand-3: ${brand["80"]};
  --vp-c-brand-soft: ${soft(brand["80"], 0.14)};
  --vp-font-family-base: ${fonts.fontFamilyBase};
  --vp-font-family-mono: ${fonts.fontFamilyMonospace};
  --credible-font-family-display: ${fonts.credibleFontFamilyDisplay};
}
.dark {
  --vp-c-brand-1: ${brand["110"]};
  --vp-c-brand-2: ${brand["90"]};
  --vp-c-brand-3: ${brand["80"]};
  --vp-c-brand-soft: ${soft(brand["110"], 0.16)};
}`;
}

export default defineConfig({
  title: "Credible",
  description: "A secret manager for CI/CD pipelines: a self-hosted server with an admin UI, and a CLI for pipelines.",
  lang: "en",
  base,
  cleanUrls: true,
  srcExclude: ["README.md"],
  // the guides link to a local server, e.g. https://localhost:8443
  ignoreDeadLinks: "localhostLinks",

  head: [
    ["link", { rel: "icon", type: "image/svg+xml", href: `${base}icon.svg` }],
    ["meta", { name: "theme-color", content: "#007075" }],
    ["style", {}, brandCss()],
  ],

  themeConfig: {
    logo: "/icon.svg",

    nav: [
      { text: "Get started", link: "/guide/getting-started" },
      { text: "Server", link: "/server/installation", activeMatch: "^/server/" },
      { text: "Concepts", link: "/concepts/folders-and-permissions", activeMatch: "^/concepts/" },
      { text: "CLI", link: "/cli/installation", activeMatch: "^/cli/" },
      { text: "Pipelines", link: "/ci-cd/", activeMatch: "^/ci-cd/" },
      { text: "Local development", link: "/local/", activeMatch: "^/local/" },
      { text: "Changelog", link: `${repoUrl}/blob/main/CHANGELOG.md` },
    ],

    sidebar: [
      {
        text: "Introduction",
        items: [{ text: "Get started", link: "/guide/getting-started" }],
      },
      {
        text: "Server",
        items: [
          { text: "Installation", link: "/server/installation" },
          { text: "Configuration", link: "/server/configuration" },
          { text: "Encryption", link: "/server/encryption" },
          { text: "Transport encryption", link: "/server/transport-encryption" },
          { text: "Token certificates", link: "/server/token-certificates" },
          { text: "Upgrading", link: "/server/upgrading" },
        ],
      },
      {
        text: "Concepts",
        items: [
          { text: "Folders and permissions", link: "/concepts/folders-and-permissions" },
          { text: "Secrets", link: "/concepts/secrets" },
          { text: "Environments", link: "/concepts/environments" },
          { text: "Transforms", link: "/concepts/transforms" },
          { text: "Clients", link: "/concepts/clients" },
          { text: "Keyless pipelines", link: "/concepts/federation" },
          { text: "Search", link: "/concepts/search" },
        ],
      },
      {
        text: "CLI",
        items: [
          { text: "Installation", link: "/cli/installation" },
          { text: "Authentication", link: "/cli/authentication" },
          { text: "Configuration", link: "/cli/configuration" },
          { text: "Project secrets", link: "/cli/manifest" },
          { text: "Commands", link: "/cli/commands" },
          { text: "Exit codes", link: "/cli/exit-codes" },
        ],
      },
      {
        text: "Pipelines",
        items: [
          { text: "Overview", link: "/ci-cd/" },
          { text: "GitHub Actions", link: "/ci-cd/github-actions" },
          { text: "GitLab CI", link: "/ci-cd/gitlab" },
          { text: "Azure DevOps", link: "/ci-cd/azure-devops" },
          { text: "Jenkins", link: "/ci-cd/jenkins" },
          { text: "TeamCity", link: "/ci-cd/teamcity" },
          { text: "Bitbucket Pipelines", link: "/ci-cd/bitbucket" },
          { text: "Docker and Kubernetes", link: "/ci-cd/docker-kubernetes" },
        ],
      },
      {
        text: "Local development",
        items: [
          { text: "Overview", link: "/local/" },
          { text: ".NET", link: "/local/dotnet" },
          { text: "Node.js", link: "/local/node" },
          { text: "Java", link: "/local/java" },
          { text: "Python", link: "/local/python" },
          { text: "Docker Compose", link: "/local/docker-compose" },
        ],
      },
    ],

    socialLinks: [{ icon: "github", link: repoUrl }],

    editLink: {
      pattern: `${repoUrl}/edit/main/docs/:path`,
      text: "Edit this page on GitHub",
    },

    search: { provider: "local" },

    footer: {
      message: `Released under the <a href="${repoUrl}/blob/main/LICENSE">MIT License</a>.`,
    },
  },

  buildEnd({ outDir }) {
    for (const script of installScripts) {
      copyFileSync(join(repoRoot, "scripts/install", script), join(outDir, script));
    }
  },
});
