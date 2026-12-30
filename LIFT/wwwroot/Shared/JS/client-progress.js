(() => {
    const dialog = document.getElementById('progress-dialog');
    const opener = document.getElementById('add-progress');
    const form = document.getElementById('progress-form');
    if (!dialog || !opener || !form) return;

    const close = () => dialog.close();
    opener.addEventListener('click', () => dialog.showModal());
    document.getElementById('close-progress').addEventListener('click', close);
    document.getElementById('cancel-progress').addEventListener('click', close);
    dialog.addEventListener('click', event => {
        if (event.target !== dialog) return;
        const bounds = dialog.getBoundingClientRect();
        if (event.clientX < bounds.left || event.clientX > bounds.right ||
            event.clientY < bounds.top || event.clientY > bounds.bottom) close();
    });
    dialog.addEventListener('close', () => opener.focus());
    if (dialog.dataset.reopen === 'true') dialog.showModal();
})();

// Long lists open in place: the first rows are enough for most visits.
document.querySelectorAll('[data-show-extra]').forEach(button => button.addEventListener('click', () => {
    button.parentElement.classList.add('shows-all'); button.remove();
}));
