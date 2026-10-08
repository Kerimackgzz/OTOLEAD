// Ortak davranışlar: tema seçici, açılır menü/panel düğmeleri, gönderim sırasında meşgul durumu.
(function () {
  "use strict";

  // ---- Tema seçici ----
  function storedTheme() {
    try { return localStorage.getItem("ld-theme") || "system"; } catch (e) { return "system"; }
  }

  function applyTheme(pref) {
    var root = document.documentElement;
    if (pref === "light" || pref === "dark") root.setAttribute("data-theme", pref);
    else root.removeAttribute("data-theme");
    try { localStorage.setItem("ld-theme", pref); } catch (e) { /* yok say */ }
  }

  document.querySelectorAll(".theme-switch input[name='theme']").forEach(function (input) {
    input.checked = input.value === storedTheme();
    input.addEventListener("change", function () { if (input.checked) applyTheme(input.value); });
  });

  // ---- Açılır panel düğmeleri: <button data-toggle="panel-id" aria-expanded="false"> ----
  document.querySelectorAll("[data-toggle]").forEach(function (button) {
    var panel = document.getElementById(button.getAttribute("data-toggle"));
    if (!panel) return;
    button.setAttribute("aria-controls", panel.id);
    button.setAttribute("aria-expanded", panel.classList.contains("is-open") ? "true" : "false");
    button.addEventListener("click", function () {
      var open = panel.classList.toggle("is-open");
      button.setAttribute("aria-expanded", open ? "true" : "false");
    });
  });

  // ---- Form gönderiminde meşgul durumu (çift gönderimi önler) ----
  function setBusy(form, busy) {
    form.querySelectorAll("[data-busy-text]").forEach(function (button) {
      if (busy) {
        button.dataset.idleText = button.textContent;
        button.textContent = button.getAttribute("data-busy-text");
        button.classList.add("is-busy");
        button.setAttribute("aria-disabled", "true");
        button.disabled = true;
      } else if (button.dataset.idleText) {
        button.textContent = button.dataset.idleText;
        button.classList.remove("is-busy");
        button.removeAttribute("aria-disabled");
        button.disabled = false;
      }
    });
  }

  document.querySelectorAll("form[data-busy-form]").forEach(function (form) {
    form.addEventListener("submit", function (event) {
      // İstemci doğrulaması gönderimi engellediyse meşgul durumuna geçme.
      setTimeout(function () { if (!event.defaultPrevented) setBusy(form, true); }, 0);
    });
    // Geri tuşuyla dönüldüğünde (bfcache) düğme kilitli kalmasın.
    window.addEventListener("pageshow", function () { setBusy(form, false); });
  });

  // ---- Doğrulama özeti hata varsa odağı oraya al ----
  var summary = document.querySelector(".validation-summary-errors");
  if (summary) {
    summary.setAttribute("tabindex", "-1");
    summary.focus();
  }
})();
