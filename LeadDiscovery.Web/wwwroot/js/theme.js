// Boyamadan önce çalışır (<head> içinde, senkron): tema titremesini önler ve `.js` sınıfını ekler.
// Tercih: "system" (varsayılan; data-theme yok, CSS prefers-color-scheme'e bakar) | "light" | "dark".
(function () {
  var root = document.documentElement;
  root.classList.add("js");

  var pref = "system";
  try { pref = localStorage.getItem("ld-theme") || "system"; } catch (e) { /* depolama kapalı olabilir */ }

  if (pref === "light" || pref === "dark") root.setAttribute("data-theme", pref);
  else root.removeAttribute("data-theme");
})();
