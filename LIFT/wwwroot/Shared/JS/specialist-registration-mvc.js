"use strict";
(() => {
  const form = document.getElementById("application-form");
  if (!form) return;
  const input = document.getElementById("certificate-files");
  const list = document.getElementById("upload-list");
  const message = document.getElementById("form-message");
  const button = document.getElementById("submit-application");
  input.addEventListener("change", () => {
    list.replaceChildren(...Array.from(input.files, file => {
      const li = document.createElement("li");
      const name = document.createElement("span");
      const size = document.createElement("small");
      name.textContent = file.name;
      size.textContent = `${(file.size / 1048576).toFixed(1)} MB`;
      li.append(name, size);
      return li;
    }));
    message.hidden = true;
  });
  form.addEventListener("submit", event => {
    message.hidden = true;
    const files = Array.from(input.files);
    let error = "";
    if (form.elements.Password.value !== form.elements.ConfirmPassword.value) error = "Passwords do not match.";
    else if (files.length < 1 || files.length > 5) error = "Upload between 1 and 5 PDF certificates.";
    else for (const file of files) {
      if (file.size > 10 * 1048576 || file.size < 5 || !file.name.toLowerCase().endsWith(".pdf")) {
        error = `“${file.name}” must be a valid PDF under 10 MB.`;
        break;
      }
    }
    if (error) { event.preventDefault(); message.textContent = error; message.hidden = false; message.scrollIntoView({ block: "center" }); return; }
    button.disabled = true;
    button.textContent = "Submitting application…";
  });
})();
