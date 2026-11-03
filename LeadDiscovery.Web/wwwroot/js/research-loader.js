// Etkin araştırma işinin yükleme ekranı (_ResearchStatus). Bunlar olmadan da sayfa çalışır ("sayfayı yenileyin" bağlantısı):
//  - adımları sırayla, yumuşak geçişle gösterir ve geçen süreyi sayar (gerçek anlık adımı iddia etmez),
//  - işin durumunu v1 ucundan (data-research-poll) arka planda sorgular; iş bitince sayfayı bir kez yeniler,
//  - uç yoksa veya sorgu üst üste başarısızsa kısa aralıkla sayfayı yeniler (en çok 30 kez).
// Yanıttan yalnızca status, startedAt ve createdAt okunur; yanıt metni sayfaya hiç yazılmaz.
(function () {
  "use strict";

  var refreshKey = "lead-research-refresh";
  var status = document.querySelector("[data-research-status][data-research-active=true]");
  if (!status) {
    try { window.sessionStorage.removeItem(refreshKey); } catch (e) { /* yok sayılır */ }
    return;
  }

  var host = status.closest("[data-research-poll]");
  var url = host && host.getAttribute("data-research-poll");
  var stepText = status.querySelector("[data-research-step]");
  var steps = Array.prototype.map.call(status.querySelectorAll("[data-research-steps] li"), function (li) { return li.textContent; });
  var elapsed = status.querySelector("[data-research-elapsed]");
  var startedAt = Date.now();
  var pollStartedAt = Date.now();
  var stepIndex = 0;
  var failures = 0;
  var maxPollMs = 30 * 60 * 1000;

  if (stepText && steps.length > 1) {
    window.setInterval(function () {
      stepIndex = (stepIndex + 1) % steps.length;
      stepText.classList.add("is-fading");
      window.setTimeout(function () {
        stepText.textContent = steps[stepIndex];
        stepText.classList.remove("is-fading");
      }, 300);
    }, 3500);
  }

  function pad(n) { return n < 10 ? "0" + n : String(n); }

  function tick() {
    if (!elapsed) return;
    var seconds = Math.max(0, Math.floor((Date.now() - startedAt) / 1000));
    elapsed.textContent = "· Geçen süre " + Math.floor(seconds / 60) + ":" + pad(seconds % 60);
    elapsed.hidden = false;
  }
  tick();
  window.setInterval(tick, 1000);

  function reloadFallback() {
    var count = 0;
    try { count = Number(window.sessionStorage.getItem(refreshKey) || 0); } catch (e) { count = 0; }
    if (count >= 30) return;
    window.setTimeout(function () {
      try { window.sessionStorage.setItem(refreshKey, String(count + 1)); } catch (e) { /* depolama yoksa sayaç tutulmaz */ }
      window.location.reload();
    }, 4000);
  }

  if (!url || !window.fetch) {
    reloadFallback();
    return;
  }

  function poll() {
    if (Date.now() - pollStartedAt > maxPollMs) return; // çok uzun sürdüyse durur; "sayfayı yenileyin" yolu kalır
    window.fetch(url, { credentials: "same-origin", headers: { "Accept": "application/json" } })
      .then(function (response) {
        if (!response.ok) throw new Error("HTTP " + response.status);
        return response.json();
      })
      .then(function (job) {
        failures = 0;
        var since = Date.parse(job.startedAt || job.createdAt);
        if (!isNaN(since) && since < startedAt) {
          startedAt = since;
          tick();
        }
        if (job.status === "Queued" || job.status === "Running") window.setTimeout(poll, 3000);
        else window.location.reload();
      })
      .catch(function () {
        failures += 1;
        if (failures >= 3) reloadFallback();
        else window.setTimeout(poll, 5000);
      });
  }

  window.setTimeout(poll, 1500);
})();
