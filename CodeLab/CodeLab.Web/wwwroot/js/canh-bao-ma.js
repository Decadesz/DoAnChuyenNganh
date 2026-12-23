// Trình duyệt tự hiển thị thông báo xác nhận. Không lưu mã vào máy dùng chung.
(() => {
    const form = document.getElementById("form-lam-bai");
    const code = form?.querySelector('textarea[name="maNguon"]');
    if (!code) return;
    function warn(event) {
        if (!code.value.trim()) return;
        event.preventDefault();
        event.returnValue = true;
    }
    function sync() {
        if (code.value.trim()) window.addEventListener("beforeunload", warn);
        else window.removeEventListener("beforeunload", warn);
    }
    code.addEventListener("input", sync);
    window.addEventListener("pageshow", sync);
    form.addEventListener("submit", () => window.removeEventListener("beforeunload", warn));
    sync();
})();
