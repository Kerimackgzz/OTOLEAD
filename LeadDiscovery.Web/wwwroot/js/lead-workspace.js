// Lead çalışma ekranı geliştirmeleri. Bunlar olmadan da sayfa tam çalışır (satır bağlantıları ?selected=… ile yeniden yükler):
//  - satıra tıklayınca sağ paneli sayfayı yenilemeden doldurur (yükleniyor / hata durumlarıyla),
//  - sıralama seçimi değişince formu otomatik gönderir.
(function () {
  "use strict";

  document.querySelectorAll("select[data-autosubmit]").forEach(function (select) {
    select.addEventListener("change", function () {
      var form = select.form;
      if (form) form.requestSubmit ? form.requestSubmit() : form.submit();
    });
  });

  // Etkin araştırma işi: durum değişene dek sayfayı kısa aralıkla yeniler (en çok 30 kez; JavaScript olmadan "sayfayı yenileyin" bağlantısı var).
  var activeJob = document.querySelector("[data-research-status][data-research-active=true]");
  if (activeJob) {
    var key = "lead-research-refresh", count = 0;
    try { count = Number(window.sessionStorage.getItem(key) || 0); } catch (e) { count = 0; }
    if (count < 30) {
      window.setTimeout(function () {
        try { window.sessionStorage.setItem(key, String(count + 1)); } catch (e) { /* depolama yoksa sayaç tutulmaz */ }
        window.location.reload();
      }, 4000);
    }
  } else {
    try { window.sessionStorage.removeItem("lead-research-refresh"); } catch (e) { /* yok sayılır */ }
  }

  var table = document.querySelector("[data-lead-table]");
  var container = document.getElementById("lead-detail");
  var content = container && container.querySelector("[data-detail-content]");
  if (!table || !container || !content) return;

  var pending = null;
  var stacked = window.matchMedia("(max-width: 1279.98px)");

  function el(tag, className, text) {
    var node = document.createElement(tag);
    if (className) node.className = className;
    if (text != null) node.textContent = text;
    return node;
  }

  function showLoading() {
    container.setAttribute("aria-busy", "true");
    content.textContent = "";
    var box = el("div", "detail-loading");
    box.setAttribute("role", "status");
    box.appendChild(el("span", "spinner")).setAttribute("aria-hidden", "true");
    box.appendChild(el("p", "form-hint", "Ayrıntılar yükleniyor…"));
    content.appendChild(box);
  }

  function showError(retry) {
    container.removeAttribute("aria-busy");
    content.textContent = "";
    var box = el("div", "notice notice-danger");
    box.setAttribute("role", "alert");
    var body = el("div");
    body.appendChild(el("span", "notice__title", "Ayrıntılar yüklenemedi"));
    body.appendChild(el("p", null, "Seçilen adayın ayrıntıları alınamadı. Bağlantınızı kontrol edip yeniden deneyin."));
    var button = el("button", "btn btn-secondary btn-sm", "Yeniden dene");
    button.type = "button";
    button.addEventListener("click", retry);
    body.appendChild(button);
    box.appendChild(body);
    content.appendChild(box);
  }

  function mark(row) {
    table.querySelectorAll("tr.is-selected").forEach(function (r) {
      r.classList.remove("is-selected");
      r.removeAttribute("aria-current");
    });
    row.classList.add("is-selected");
    row.setAttribute("aria-current", "true");
  }

  function select(row, href, fromKeyboard) {
    if (pending) pending.abort();
    pending = new AbortController();
    var signal = pending.signal;
    var retry = function () { select(row, href, fromKeyboard); };

    mark(row);
    showLoading();

    fetch(row.getAttribute("data-detail-url"), { headers: { "X-Requested-With": "fetch" }, signal: signal })
      .then(function (response) {
        if (!response.ok) throw new Error("HTTP " + response.status);
        return response.text();
      })
      .then(function (html) {
        content.innerHTML = html;
        container.removeAttribute("aria-busy");

        var url = new URL(href, window.location.href);
        url.hash = "";
        window.history.replaceState(null, "", url);

        var heading = content.querySelector("[data-detail-heading]");
        if (heading && fromKeyboard) heading.focus();
        if (stacked.matches) container.scrollIntoView({ block: "start" });
      })
      .catch(function (error) {
        if (error && error.name === "AbortError") return;
        showError(retry);
      });
  }

  table.addEventListener("click", function (event) {
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;

    var row = event.target.closest("tr[data-lead-id]");
    if (!row) return;

    var link = row.querySelector("a.lead-name");
    var clickedLink = event.target.closest("a");
    if (!link || (clickedLink && clickedLink !== link)) return;

    event.preventDefault();
    if (row.classList.contains("is-selected") && !container.hasAttribute("aria-busy") && content.querySelector("[data-detail-heading]")) {
      if (stacked.matches) container.scrollIntoView({ block: "start" });
      return;
    }
    select(row, link.href, event.detail === 0);
  });
})();
