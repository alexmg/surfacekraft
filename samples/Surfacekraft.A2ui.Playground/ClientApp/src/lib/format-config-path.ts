/**
 * Redacts local OS user-profile path segments (`C:\Users\<name>\AppData\Local\...`,
 * `C:\Users\<name>\...`, `/Users/<name>/...`, `/home/<name>/...`) so drawer footers and
 * screenshots never expose the developer's local username.
 */
export function formatConfigPath(raw: string): string {
  const localAppData = raw.replace(
    /^[A-Za-z]:\\Users\\[^\\]+\\AppData\\Local\\/i,
    "%LOCALAPPDATA%\\",
  );
  if (localAppData !== raw) return localAppData;
  const winHome = raw.replace(/^[A-Za-z]:\\Users\\[^\\]+\\/i, "~\\");
  if (winHome !== raw) return winHome;
  return raw.replace(/^\/(?:Users|home)\/[^/]+\//i, "~/");
}
