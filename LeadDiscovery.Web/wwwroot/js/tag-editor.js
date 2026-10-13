// Etiket düzenleyici: satır sonu ayrımlı bir <textarea> alanını eklenebilir / silinebilir / düzenlenebilir etiketlere çevirir.
// JavaScript yoksa textarea aynen çalışır ("her satıra bir değer"). Gönderilen değer her durumda textarea içindedir.
//
// İşaretleme sözleşmesi (bkz. Views/Shared/_TagEditor.cshtml):
//   <fieldset data-tag-editor data-suggested='["…"]' data-track-origin data-label="Sektörler" data-placeholder="Ekleyin">
//     <div data-tag-fallback> <textarea data-tag-source name="…"></textarea> … </div>
//   </fieldset>
(function () {
  "use strict";

  var MAX_ITEMS = 40;
  var MAX_LENGTH = 80;

  function norm(s) { return s.trim().toLocaleLowerCase("tr-TR"); }

  function el(tag, className, text) {
    var node = document.createElement(tag);
    if (className) node.className = className;
    if (text != null) node.textContent = text;
    return node;
  }

  function enhance(root) {
    var source = root.querySelector("[data-tag-source]");
    if (!source) return;

    var label = root.getAttribute("data-label") || "Değerler";
    var suggested = [];
    try { suggested = JSON.parse(root.getAttribute("data-suggested") || "[]"); } catch (e) { suggested = []; }
    var suggestedKeys = suggested.map(norm);
    // Yalnızca ICP alanlarında: başlangıç önerisinde olmayan değerler "sizin eklediğiniz" diye işaretlenir.
    var trackOrigin = root.hasAttribute("data-track-origin");

    var values = [];
    function readSource() {
      var seen = {};
      values = source.value.split(/\r?\n/).map(function (v) { return v.trim(); }).filter(function (v) {
        var key = norm(v);
        if (!v || seen[key]) return false;
        seen[key] = true;
        return true;
      });
    }
    readSource();

    var fallback = root.querySelector("[data-tag-fallback]");
    if (fallback) fallback.hidden = true;

    var box = el("div", "tag-editor__box");
    var list = el("ul", "chips");
    list.setAttribute("aria-label", label + " değerleri");
    var input = el("input", "tag-editor__input");
    input.type = "text";
    input.setAttribute("aria-label", label + " için yeni değer");
    input.placeholder = root.getAttribute("data-placeholder") || "Değer ekleyin";
    input.setAttribute("autocomplete", "off");
    box.appendChild(list);
    box.appendChild(input);

    var removedBox = el("div", "tag-editor__removed");
    removedBox.hidden = true;
    var live = el("div", "visually-hidden");
    live.setAttribute("role", "status");
    live.setAttribute("aria-live", "polite");

    root.appendChild(box);
    root.appendChild(removedBox);
    root.appendChild(live);

    function announce(message) {
      live.textContent = "";
      window.setTimeout(function () { live.textContent = message; }, 30);
    }

    function has(value) { return values.some(function (v) { return norm(v) === norm(value); }); }

    function commit() {
      source.value = values.join("\n");
      render();
    }

    function add(raw) {
      var added = 0;
      raw.split(/[\r\n,;]+/).forEach(function (part) {
        var value = part.trim();
        if (!value) return;
        if (value.length > MAX_LENGTH) { announce("Değer en fazla " + MAX_LENGTH + " karakter olabilir."); return; }
        if (values.length >= MAX_ITEMS) { announce("En fazla " + MAX_ITEMS + " değer eklenebilir."); return; }
        if (has(value)) return;
        values.push(value);
        added++;
        announce(value + " eklendi.");
      });
      if (added) commit();
    }

    function remove(index) {
      var removed = values.splice(index, 1)[0];
      commit();
      announce(removed + " kaldırıldı.");
      input.focus();
    }

    function startEdit(index, labelButton) {
      var editor = el("input", "chip__edit");
      editor.type = "text";
      editor.value = values[index];
      editor.setAttribute("aria-label", "Değeri düzenle");
      var done = false;

      function finish(save) {
        if (done) return;
        done = true;
        var next = editor.value.trim();
        if (save && next && next.length <= MAX_LENGTH && (norm(next) === norm(values[index]) || !has(next))) {
          values[index] = next;
        } else if (save && !next) {
          values.splice(index, 1);
        }
        commit();
        input.focus();
      }

      editor.addEventListener("keydown", function (event) {
        if (event.key === "Enter") { event.preventDefault(); finish(true); }
        else if (event.key === "Escape") { event.preventDefault(); finish(false); }
      });
      editor.addEventListener("blur", function () { finish(true); });
      labelButton.replaceWith(editor);
      editor.focus();
      editor.select();
    }

    function render() {
      list.textContent = "";
      values.forEach(function (value, index) {
        var isAdded = trackOrigin && suggestedKeys.indexOf(norm(value)) === -1;
        var item = el("li", "chip" + (isAdded ? " is-added" : ""));

        var labelButton = el("button", "chip__label", value);
        labelButton.type = "button";
        labelButton.setAttribute("aria-label", "Düzenle: " + value + (isAdded ? " (sizin eklediğiniz)" : ""));
        labelButton.addEventListener("click", function () { startEdit(index, labelButton); });

        var removeButton = el("button", "chip__remove", "×");
        removeButton.type = "button";
        removeButton.setAttribute("aria-label", "Kaldır: " + value);
        removeButton.addEventListener("click", function () { remove(index); });

        item.appendChild(labelButton);
        item.appendChild(removeButton);
        list.appendChild(item);
      });

      // Kaldırılmış önerileri geri alınabilir şekilde göster.
      var removed = suggested.filter(function (s) { return !has(s); });
      removedBox.textContent = "";
      removedBox.hidden = removed.length === 0;
      if (removed.length) {
        removedBox.appendChild(el("span", null, "Kaldırılan öneriler:"));
        removed.forEach(function (value) {
          var restore = el("button", "tag-editor__restore", value);
          restore.type = "button";
          restore.setAttribute("aria-label", "Geri al: " + value);
          restore.addEventListener("click", function () {
            values.push(value);
            commit();
            announce(value + " geri alındı.");
            input.focus();
          });
          removedBox.appendChild(restore);
        });
      }
    }

    input.addEventListener("keydown", function (event) {
      if (event.key === "Enter" || event.key === ",") {
        event.preventDefault();          // Enter formu göndermesin
        if (input.value.trim()) { add(input.value); input.value = ""; }
      }
    });
    input.addEventListener("paste", function (event) {
      var text = (event.clipboardData || window.clipboardData).getData("text");
      if (/[\r\n,;]/.test(text)) { event.preventDefault(); add(text); }
    });
    input.addEventListener("blur", function () {
      if (input.value.trim()) { add(input.value); input.value = ""; }
    });

    // Form gönderilmeden önce yazılmış ama eklenmemiş metni kaybetme.
    if (source.form) {
      source.form.addEventListener("submit", function () {
        if (input.value.trim()) { add(input.value); input.value = ""; }
      }, true);
    }

    render();
  }

  document.querySelectorAll("[data-tag-editor]").forEach(enhance);
})();
