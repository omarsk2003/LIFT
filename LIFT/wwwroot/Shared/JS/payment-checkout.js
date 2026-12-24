"use strict";
(() => {
    const form = document.querySelector("[data-payment-checkout]");
    if (!form) return;
    const fields = form.querySelector("[data-demo-card]");
    const button = form.querySelector("[data-payment-submit]");
    const result = form.querySelector("[data-payment-result]");
    const number = fields?.querySelector("[data-card-number]");
    const expiry = fields?.querySelector("[data-card-expiry]");
    const code = fields?.querySelector("[data-card-code]");
    const cliqFields = form.querySelector("[data-cliq-fields]");
    const cliqType = form.querySelector("[data-cliq-identifier-type]");
    const cliqIdentifier = form.querySelector("[data-cliq-identifier]");
    const cliqLabel = form.querySelector("[data-cliq-identifier-label]");
    function syncCliqIdentifier() {
        if (!cliqIdentifier) return;
        const mobile = cliqType.value === "mobile";
        cliqIdentifier.value = "";
        cliqIdentifier.inputMode = mobile ? "tel" : "text";
        cliqIdentifier.placeholder = mobile ? "0790000000" : "alex.test";
        cliqIdentifier.pattern = mobile ? "(?:07[789][0-9]{7}|\\+9627[789][0-9]{7})" : "[A-Za-z][A-Za-z0-9._-]{1,29}";
        cliqIdentifier.title = mobile ? "Enter a Jordanian mobile number, e.g. 0790000000 or +962790000000." : "Use 2–30 characters, starting with a letter; letters, numbers, dots, underscores and hyphens only.";
        cliqLabel.textContent = mobile ? "Mobile number · رقم الموبايل" : "CliQ alias · الاسم المستعار";
    }
    cliqType?.addEventListener("change", syncCliqIdentifier);
    syncCliqIdentifier();
    const method = () => form.querySelector('input[name="Provider"]:checked')?.value;
    function clearDetails() {
        fields?.querySelectorAll("input").forEach(input => { input.value = ""; input.setCustomValidity(""); });
    }
    function sync() {
        const selected = method();
        if (fields) fields.hidden = fields.disabled = selected !== "card_demo";
        if (cliqFields) {
            cliqFields.hidden = cliqFields.disabled = selected !== "cliq";
            if (selected !== "cliq") cliqFields.querySelectorAll("input").forEach(input => { input.value = ""; });
        }
        form.querySelectorAll("[data-method-note]").forEach(note => { note.hidden = note.dataset.methodNote !== selected; });
        button.textContent = selected === "card_demo" ? "Preview card payment →" : selected === "cliq" ? "Send CliQ test request →" : "Continue to PayPal →";
        button.disabled = !selected;
        result.hidden = true;
        if (selected !== "card_demo") clearDetails();
    }
    form.querySelectorAll('input[name="Provider"]').forEach(input => input.addEventListener("change", sync));
    number?.addEventListener("input", () => {
        number.value = number.value.replace(/\D/g, "").slice(0, 16).replace(/(.{4})(?=.)/g, "$1 ");
        number.setCustomValidity(number.value === "4242 4242 4242 4242" ? "" : "Use only the test card 4242 4242 4242 4242.");
    });
    expiry?.addEventListener("input", () => {
        const digits = expiry.value.replace(/\D/g, "").slice(0, 4);
        expiry.value = digits.length > 2 ? digits.slice(0, 2) + "/" + digits.slice(2) : digits;
        expiry.setCustomValidity("");
    });
    code?.addEventListener("input", () => {
        code.value = code.value.replace(/\D/g, "").slice(0, 3);
        code.setCustomValidity(code.value === "123" ? "" : "Use the test security code 123.");
    });
    // Validate before native form validation, including values restored by the browser.
    function validateDemo() {
        if (method() !== "card_demo") return;
        number.setCustomValidity(number.value.replace(/\s/g, "") === "4242424242424242" ? "" : "Use only the test card shown above.");
        code.setCustomValidity(code.value === "123" ? "" : "Use the test security code 123.");
        const parts = /^(0[1-9]|1[0-2])\/(\d{2})$/.exec(expiry.value);
        const now = new Date();
        const valid = parts && new Date(2000 + Number(parts[2]), Number(parts[1]), 1) > now;
        expiry.setCustomValidity(valid ? "" : "Enter a future expiration date as MM/YY.");
    }
    button.addEventListener("click", validateDemo);
    form.addEventListener("submit", event => {
        if (method() !== "card_demo") return;
        event.preventDefault();
        validateDemo();
        if (!form.reportValidity()) return;
        // No fetch, storage, form submission, or paid-plan activation in the demo.
        if (number.value.replace(/\s/g, "") !== "4242424242424242" || code.value !== "123" ||
            !/^(0[1-9]|1[0-2])\/\d{2}$/.test(expiry.value)) return;
        result.textContent = "Demo complete — your test card details were validated. No charge was made and your membership has not changed.";
        result.hidden = false;
        clearDetails();
        result.focus();
    });
    window.addEventListener("pagehide", () => {
        clearDetails();
        cliqFields?.querySelectorAll("input").forEach(input => { input.value = ""; });
    });
    sync();
})();
