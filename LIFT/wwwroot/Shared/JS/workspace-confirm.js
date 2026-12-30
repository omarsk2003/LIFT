// Anything that deletes, rejects or cancels asks first and names what will happen.
document.addEventListener('submit', async event => {
  const form = event.target, { submitter } = event;
  const asks = submitter?.dataset.confirm ? submitter : form;
  if (!asks.dataset?.confirm || form.dataset.confirmed || !window.LiftNotice?.confirm) return;
  event.preventDefault();
  event.stopPropagation();
  if (!await window.LiftNotice.confirm(asks.dataset.confirm, { title: asks.dataset.confirmTitle, confirmText: asks.dataset.confirmAction, cancelText: 'Go back' })) return;
  form.dataset.confirmed = 'true';
  form.requestSubmit(submitter?.form === form ? submitter : undefined);
}, true);

// A plan decision other than approval needs its reason; say so before sending.
document.querySelectorAll('[data-plan-decision]').forEach(form => {
  const reason = form.elements.Reason;
  form.querySelectorAll('button[name=Decision]').forEach(button => button.addEventListener('click', () => {
    const missing = button.hasAttribute('data-needs-reason') && !reason.value.trim();
    reason.setCustomValidity(missing ? window.LiftLanguage?.t('Write the reason or question first.') ?? 'Write the reason or question first.' : '');
  }));
  reason.addEventListener('input', () => reason.setCustomValidity(''));
});
