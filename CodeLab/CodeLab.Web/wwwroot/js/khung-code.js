(() => {
    "use strict";
    const mode = lang => ({
        python3:"text/x-python", python:"text/x-python", csharp:"text/x-csharp",
        cpp:"text/x-c++src", cpp14:"text/x-c++src", cpp17:"text/x-c++src",
        cpp20:"text/x-c++src", java:"text/x-java"
    }[lang.toLowerCase()] || "text/plain");

    // Đồng bộ textarea gốc để MVC nhận đúng tên trường, kể cả khi dùng Ctrl + Enter.
    function editor(field, lang, changed, sample) {
        let cm, loading = false, leaveTab = false;
        const update = () => {
            if (loading) return;
            if (cm) field.value = cm.getValue();
            changed();
        };
        if (window.CodeMirror) {
            const keys = {
                Tab(c) {
                    if (leaveTab) { leaveTab = false; return CodeMirror.Pass; }
                    if (c.somethingSelected()) c.indentSelection("add");
                    else c.replaceSelection(" ".repeat(4 - c.getCursor().ch % 4), "end", "+input");
                },
                "Shift-Tab": c => c.indentSelection("subtract"),
                Esc() { leaveTab = true; return CodeMirror.Pass; }
            };
            if (sample) keys["Cmd-Enter"] = keys["Ctrl-Enter"] = () => field.form.requestSubmit(sample);
            cm = CodeMirror.fromTextArea(field, {
                mode:mode(lang), theme:"material-darker", lineNumbers:true, tabSize:4,
                indentUnit:4, indentWithTabs:false, extraKeys:keys, lineWrapping:true,
                screenReaderLabel:field.getAttribute("aria-label") || "Mã nguồn"
            });
            field.required = false;
            cm.on("change", update);
            cm.on("keydown", (_, e) => {
                if (e.key !== "Escape" && e.key !== "Tab") leaveTab = false;
                if (sample && e.key === "Enter" && (e.ctrlKey || e.metaKey)) {
                    e.preventDefault();
                    if (!e.repeat) field.form.requestSubmit(sample);
                }
            });
        } else field.addEventListener("input", update);
        return {
            set(text, language = lang) {
                loading = true;
                field.value = text;
                if (cm) {
                    cm.setOption("mode", mode(language));
                    cm.setValue(field.value);
                    cm.clearHistory();
                }
                loading = false;
            },
            refresh() { cm?.refresh(); },
            focus() { if (cm) cm.focus(); else field.focus(); }
        };
    }

    for (const panel of document.querySelectorAll(".seed-panel")) {
        const field = panel.querySelector("[data-mode]");
        const check = field.form.querySelector('input[name="ngonNgu"][value="' + panel.dataset.id + '"]');
        const fill = panel.querySelector("[data-fill]"), clear = panel.querySelector("[data-empty]");
        const base = panel.querySelector("[data-default]").value;
        let ed;
        function init() {
            if (panel.hidden || !panel.open) return;
            ed ??= editor(field, field.dataset.mode, () => {});
            ed.refresh();
        }
        function show() {
            panel.hidden = !check.checked;
            init();
        }
        function replace(text) {
            if (field.value && !confirm("Thay toàn bộ khung hiện tại?")) return;
            init();
            ed.set(text);
            ed.focus();
        }
        panel.addEventListener("toggle", init);
        check.addEventListener("change", show);
        fill.hidden = !base;
        clear.hidden = false;
        fill.onclick = () => replace(base);
        clear.onclick = () => replace("");
        show();
    }

    const form = document.getElementById("form-lam-bai");
    if (!form) return;
    const find = s => form.querySelector(s);
    const field = find("#source"), sel = find('[name="maNgonNgu"]');
    const reset = find("[data-reset]"), recover = find("[data-recover]");
    const status = find("[data-draft]"), count = find("[data-length]");
    if (!sel.options.length) {
        form.querySelectorAll('button[type="submit"]').forEach(b => b.disabled = true);
        return;
    }
    const base = "CodeLab:nhap:1:" + encodeURIComponent(form.dataset.user) + ":" + form.dataset.task + ":";
    const seeds = new Map([...form.querySelectorAll("[data-seed]")].map(t => [t.dataset.seed,t.value]));
    const sessions = new Map();
    let storageOk = true;
    function get(k) {
        try { return sessionStorage.getItem(base + k); }
        catch { storageOk = false; return null; }
    }
    function put(k,v) {
        try {
            if (v == null) sessionStorage.removeItem(base + k);
            else sessionStorage.setItem(base + k,v);
        } catch { storageOk = false; }
    }
    const sent = form.dataset.sent === "yes";
    const savedLang = get("lang");
    if (!sent && seeds.has(savedLang)) sel.value = savedLang;
    let id = sel.value;
    const language = () => sel.selectedOptions[0].dataset.mode;
    const current = () => sessions.get(id);
    function draw(message) {
        const s = current();
        count.textContent = field.value.length + " / 50000";
        count.toggleAttribute("data-error", field.value.length > 50000);
        recover.hidden = s.alt == null;
        status.toggleAttribute("data-error", !storageOk);
        status.textContent = storageOk ? message : "Không lưu được nháp. Hãy sao chép mã trước khi rời trang.";
    }
    function changed() {
        const s = current();
        s.text = field.value;
        s.dirty = s.text !== seeds.get(id);
        // Khi mở mã cũ, giữ nháp trước đó riêng tới khi người dùng chọn bản cần dùng.
        if (s.alt != null) {
            draw("Có nháp khác. Mở nháp để xem lại hoặc chọn Lưu đè.");
            return;
        }
        put(id,s.dirty ? s.text : null);
        put("lang",id);
        draw(s.dirty ? "Đã lưu nháp trong tab này" : "Đang dùng khung mẫu");
    }
    const ed = editor(field, language(), changed, find('button[value="mau"]'));
    const overwrite = document.createElement("button");
    overwrite.type = "button";
    overwrite.className = "btn btn-sm btn-outline-secondary";
    overwrite.textContent = "Lưu đè";
    recover.after(overwrite);
    function load(server) {
        if (!sessions.has(id)) {
            const draft = get(id);
            const text = server ? field.value : draft ?? seeds.get(id);
            const alt = server && draft != null && draft !== text ? draft : null;
            sessions.set(id,{text,alt,dirty:text !== seeds.get(id)});
        }
        const s = current();
        ed.set(s.text,language());
        overwrite.hidden = s.alt == null;
        put("lang",id);
        draw(s.alt != null ? "Đang xem mã đã gửi. Có một nháp khác." :
            server ? "Mã đã gửi" : s.dirty ? "Đã mở nháp" : "Khung khởi tạo");
    }
    reset.hidden = find("[data-help]").hidden = false;
    load(sent);
    sel.addEventListener("change", () => {
        if (sel.value === id) return;
        if (current().dirty && !confirm("Đổi ngôn ngữ? Mã đang viết vẫn được giữ khi bạn chuyển lại trên trang này.")) {
            sel.value = id; return;
        }
        id = sel.value;
        load(false);
    });
    function choose(text) {
        current().alt = null;
        overwrite.hidden = true;
        ed.set(text,language());
        changed();
        ed.focus();
    }
    reset.onclick = () => {
        if (confirm("Xóa nháp và thay toàn bộ mã của ngôn ngữ này bằng khung ban đầu?")) choose(seeds.get(id));
    };
    recover.onclick = () => {
        if (confirm("Thay nội dung đang mở bằng bản nháp trước đó?")) choose(current().alt);
    };
    overwrite.onclick = () => {
        if (confirm("Thay bản nháp trước đó bằng mã đang mở?")) choose(field.value);
    };
    find("[data-expand]").addEventListener("click", () => { ed.refresh(); ed.focus(); });
    document.addEventListener("keydown", e => {
        if (e.key === "Escape") requestAnimationFrame(() => ed.refresh());
    });
    form.querySelector('label[for="source"]').onclick = e => { e.preventDefault(); ed.focus(); };
    let leaving = false;
    form.addEventListener("submit", e => {
        if (!field.value.trim() || field.value.replaceAll("\n","\r\n").length > 50000) {
            e.preventDefault();
            e.stopImmediatePropagation();
            status.textContent = "Nhập từ 1 đến 50.000 ký tự trước khi gửi.";
            ed.focus();
            return;
        }
        leaving = true;
    },true);
    window.addEventListener("pageshow", () => { leaving = false; sel.value = id; ed.refresh(); });
    window.addEventListener("beforeunload", e => {
        if (leaving || ![...sessions.values()].some(s => s.dirty)) return;
        e.preventDefault();
        e.returnValue = true;
    });
})();
