// The language of the UI and the culture its dates and numbers are formatted in, worked out before Blazor starts: the
// language chosen in this browser, else the browser's, in the region the browser prefers for it. The server does the same
// for its pages and messages (RequestCulture.cs, LanguageCookie.cs).

/** The supported languages with the culture used when the browser doesn't prefer a region (Languages.All). */
export const defaultCultures: Record<string, string> = { en: "en-US", de: "de-DE" };

/** The language used when none is chosen or supported (Languages.Default). */
export const defaultLanguage = "en";

/** Whether the browser's language is followed; not until all texts are translated (Languages.IsSelectionEnabled). */
export const followBrowser = false;

const cookieName = ".AspNetCore.Culture";

declare const Blazor: { start(options: { applicationCulture?: string }): Promise<void> };

/**
 * Picks the language and the culture.
 * @param chosen The chosen language, or null for the browser's.
 * @param preferred The browser's languages, the most preferred first.
 * @param follow Whether the browser's language is used if none was chosen. If it isn't, the texts are in the default
 * language and the culture is left to Blazor, which formats dates and numbers as the browser does.
 */
export function pick(
  chosen: string | null,
  preferred: readonly string[],
  follow: boolean,
): { language: string; culture?: string } {
  if (!chosen && !follow) {
    return { language: defaultLanguage };
  }

  const language =
    chosen ?? preferred.map(languageOf).find((l) => Object.hasOwn(defaultCultures, l)) ?? defaultLanguage;
  const culture = preferred.find((c) => languageOf(c) === language && /^[a-z]+-([a-z]{2}|\d{3})$/i.test(c));
  return { language, culture: culture ?? defaultCultures[language] };
}

function languageOf(culture: string): string {
  return culture.split("-")[0].toLowerCase();
}

/** The language chosen in this browser, or null if none is. */
export function getChosen(): string | null {
  const cookie = document.cookie.split("; ").find((c) => c.startsWith(`${cookieName}=`));
  if (!cookie) {
    return null;
  }

  let value: string;
  try {
    value = decodeURIComponent(cookie.slice(cookieName.length + 1));
  } catch {
    // malformed, e.g. set by another app on the same host
    return null;
  }

  const language = /(?:^|\|)uic=([^|]*)/.exec(value)?.[1];
  return language && Object.hasOwn(defaultCultures, language) ? language : null;
}

/** Chooses a language in this browser, or its own with null, and reloads the page to apply it. */
export function choose(language: string | null) {
  const value = language ? encodeURIComponent(`c=${language}|uic=${language}`) : "";
  const maxAge = language ? 365 * 24 * 60 * 60 : 0;
  const secure = location.protocol === "https:" ? "; secure" : "";
  document.cookie = `${cookieName}=${value}; path=/; max-age=${maxAge}; samesite=lax${secure}`;
  location.reload();
}

/** The language of the texts. */
export function getLanguage(): string {
  return document.documentElement.lang;
}

/** Sets the texts of the error bar in index.html, which Blazor shows when it fails and so can't render itself. */
export function setErrorTexts(message: string, reload: string) {
  const bar = document.getElementById("blazor-error-ui");
  bar?.querySelector(".message")?.replaceChildren(message);
  bar?.querySelector(".reload")?.replaceChildren(reload);
}

/** Starts the app in the picked language. */
export async function start() {
  let picked: ReturnType<typeof pick> = { language: defaultLanguage };
  try {
    picked = pick(getChosen(), navigator.languages, followBrowser);
  } catch (error) {
    // the app works without it, in the default language
    console.error("The language couldn't be picked.", error);
  }

  const { language, culture } = picked;
  document.documentElement.lang = language;
  await Blazor.start({ applicationCulture: culture });
}
