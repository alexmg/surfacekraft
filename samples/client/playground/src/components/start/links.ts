/** A public repo of this site, from NEXT_PUBLIC_REPO_URL. */
export const REPO_URL: string | undefined =
  process.env.NEXT_PUBLIC_REPO_URL?.trim() || undefined;

/** Documentation entry point for A2UI.NET. */
export const DOCS_URL = "https://github.com/alexmg/a2ui-dotnet#readme";

/** This site's source: NEXT_PUBLIC_REPO_URL when set, else the a2ui-dotnet repository. */
export const SOURCE_URL = REPO_URL ?? "https://github.com/alexmg/a2ui-dotnet";
