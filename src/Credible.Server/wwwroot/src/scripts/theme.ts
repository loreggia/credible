// Applies the Fluent UI design tokens (the same light and dark themes as the admin UI) to the static Identity pages.
// Loaded in the <head>, so the page doesn't flash in the wrong theme.
import { webDarkTheme, webLightTheme } from "@fluentui/tokens";

// where the admin UI (Fluent UI Blazor) stores the theme the user picked: { mode: "light" | "dark" | "system" }
const storageKey = "fluentui-blazor:theme-settings";
const systemDark = window.matchMedia("(prefers-color-scheme: dark)");

function storedMode(): string | undefined {
  try {
    return JSON.parse(localStorage.getItem(storageKey) ?? "null")?.mode;
  } catch {
    return undefined;
  }
}

function isDark(): boolean {
  const mode = storedMode();
  return mode === "dark" || (mode !== "light" && systemDark.matches);
}

function applyTheme() {
  const dark = isDark();
  const root = document.documentElement;

  for (const [name, value] of Object.entries(dark ? webDarkTheme : webLightTheme)) {
    root.style.setProperty(`--${name}`, String(value));
  }

  root.dataset.theme = dark ? "dark" : "light";
}

applyTheme();
systemDark.addEventListener("change", applyTheme);
window.addEventListener("storage", (e) => {
  if (e.key === storageKey) {
    applyTheme();
  }
});
