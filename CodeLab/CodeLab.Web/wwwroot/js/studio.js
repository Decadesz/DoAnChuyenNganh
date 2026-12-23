(() => {
    const $ = (selector, root = document) => root.querySelector(selector);
    const all = (selector, root = document) => [...root.querySelectorAll(selector)];
    all("img.cover").forEach(img => {
        img.addEventListener("error", () => img.hidden = true);
        if (img.complete && !img.naturalWidth) img.hidden = true;
    });
    const list = $("[data-lessons]");
    if (list) {
        if (matchMedia("(max-width:991px)").matches) list.open = false;
        const current = $("[aria-current]", list);
        if (current && list.open) list.scrollTop = Math.max(0, current.offsetTop - list.clientHeight / 2);
    }
    all("[data-reveal]").forEach(label => {
        const fields = all('input[type="password"]', label.closest("form"));
        if (!fields.length) return;
        label.hidden = false;
        const box = $("input", label);
        box.onchange = () => fields.forEach(field => field.type = box.checked ? "text" : "password");
        window.addEventListener("pageshow", () => { box.checked = false; box.onchange(); });
    });
    // Giữ bảng thật cho trình đọc màn hình. CSS chỉ xếp lại ô trên màn hình nhỏ.
    if (/^(DonHang-Index|QuanTri-TaiKhoan|BaiTap-Index|BaiGiang-Index|ChuongHoc-Index|KhoaHoc-Index|TienDo-LichSu|LuyenTap-(KetQua|Nop))$/.test(document.body.dataset.page)) {
        all(".table-responsive table").forEach(table => {
            const heads = all("thead th", table);
            if (!heads.length) return;
            table.classList.add("stack");
            all("tbody tr", table).forEach(row => [...row.cells].forEach((td, i) => {
                td.dataset.label = heads[i]?.textContent.trim() || "";
            }));
        });
    }
    const only = $("[data-unsolved]");
    if (only) {
        only.hidden = false;
        const filter = () => {
            const checked = $("input", only).checked;
            all('[data-solved="yes"]').forEach(row => row.hidden = checked);
            all("[data-exercises]").forEach(group => group.hidden = checked && !$('[data-solved="no"]', group));
            $("[data-all-done]").hidden = !checked || !!$('[data-solved="no"]');
        };
        only.onchange = filter;
        filter();
    }
    const search = $("#filter-exercises");
    if (search) {
        search.hidden = false;
        const norm = text => text.toLowerCase().normalize("NFD").replace(/[\u0300-\u036f]/g,"").replaceAll("đ","d");
        const rows = all("tbody tr", search.nextElementSibling).filter(row => row.cells.length > 1);
        const filter = () => {
            const term = norm($("input", search).value.trim());
            rows.forEach(row => row.hidden = !norm(row.cells[0].textContent + " " + row.cells[2].textContent).includes(term));
            $("output", search).textContent = rows.filter(row => !row.hidden).length + " bài tập";
        };
        search.oninput = filter;
        filter();
    }
    const form = $("#form-lam-bai");
    if (!form) return;
    const code = $("#source", form), expand = $("[data-expand]", form);
    const sample = $('button[value="mau"]', form);
    const msg = $("[data-running]", form);
    expand.hidden = false;
    function toggle() {
        const active = form.classList.toggle("expanded");
        expand.setAttribute("aria-pressed", String(active));
        expand.textContent = active ? "Thu nhỏ · Esc" : "Mở rộng";
        code.focus();
    }
    expand.onclick = toggle;
    code.addEventListener("keydown", e => {
        if (sample && (e.ctrlKey || e.metaKey) && e.key === "Enter") {
            e.preventDefault();
            if (!e.repeat) form.requestSubmit(sample);
        }
    });
    if (sample) sample.textContent = "Chạy thử · Ctrl + Enter";
    document.addEventListener("keydown", e => {
        if (e.key === "Escape" && form.classList.contains("expanded")) toggle();
    });
    // Không disable nút gửi vì MVC cần giá trị thaoTac của nút được nhấn.
    form.addEventListener("submit", e => {
        if (form.hasAttribute("aria-busy")) { e.preventDefault(); return; }
        form.setAttribute("aria-busy", "true");
        msg.textContent = e.submitter === sample ? "Đang chạy ví dụ…" : "Đang chấm bài…";
    });
    window.addEventListener("pageshow", () => {
        form.removeAttribute("aria-busy");
        msg.textContent = "";
    });
    const result = $("[data-output]") || $(".validation-summary-errors", form);
    if (result) { result.scrollIntoView({block:"center"}); result.focus({preventScroll:true}); }
})();
