// [JSImport] module "site.interop" (see SiteJs.cs). Plain values in, plain values out.

export function copyText(text) {
  navigator.clipboard?.writeText(text).catch(() => {});
}

export function setTitle(title) {
  document.title = title;
}

// The theme lives on <html data-theme="dark|light"> (set before first paint by index.html),
// so CSS and Tailwind's dark: variant can both read it, and it survives a reload.

export function getTheme() {
  return document.documentElement.dataset.theme === "dark" ? "dark" : "light";
}

export function setTheme(theme) {
  var dark = theme === "dark";
  document.documentElement.dataset.theme = dark ? "dark" : "light";
  try {
    localStorage.setItem("theme", dark ? "dark" : "light");
  } catch (_) {}
}
