(() => {
    const dialog = document.getElementById('progress-dialog');
    const opener = document.getElementById('add-progress');
    const form = document.getElementById('progress-form');
    if (!dialog || !opener || !form) return;

    const frequency = form.elements.namedItem('Form.Frequency');
    const water = form.elements.namedItem('Form.WaterMl');
    const updatePeriod = () => {
        const weekly = frequency.value === 'weekly';
        document.getElementById('daily-water-fields').hidden = weekly;
        water.disabled = weekly;
        document.getElementById('progress-date-label').textContent = weekly ? 'Week ending' : 'Date';
        document.getElementById('progress-period-help').textContent = weekly
            ? 'Review the seven days ending on the selected date.'
            : 'Record your progress for the selected day.';
    };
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
    frequency.addEventListener('change', updatePeriod);
    updatePeriod();
    if (dialog.dataset.reopen === 'true') dialog.showModal();
})();
