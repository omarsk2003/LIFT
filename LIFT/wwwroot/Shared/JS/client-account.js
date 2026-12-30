(() => {
  const input = document.getElementById('account-photo-file');
  const form = document.getElementById('account-photo-form');
  const error = document.getElementById('account-photo-error');
  const fail = text => { error.textContent = text; error.hidden = false; input.value = ''; };
  for (const id of ['account-photo-pick', 'account-photo-pick-text'])
    document.getElementById(id)?.addEventListener('click', () => input.click());
  input?.addEventListener('change', async () => {
    const file = input.files[0];
    if (!file) return;
    error.hidden = true;
    try {
      // A square 512px copy is uploaded: small, upright, and without the original's location data.
      const image = await createImageBitmap(file);
      const side = Math.min(image.width, image.height);
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = Math.min(512, side);
      const context = canvas.getContext('2d');
      context.fillStyle = '#fff'; context.fillRect(0, 0, canvas.width, canvas.height);
      context.drawImage(image, (image.width - side) / 2, (image.height - side) / 2, side, side, 0, 0, canvas.width, canvas.height);
      const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', .9));
      if (!blob) throw new Error('empty');
      const files = new DataTransfer();
      files.items.add(new File([blob], 'photo.jpg', { type: 'image/jpeg' }));
      input.files = files.files;
      form.submit();
    } catch { fail('This photo could not be read. Use a JPG, PNG or WebP photo.'); }
  });

  const password = document.getElementById('account-password');
  if (password) {
    const [current, next, again] = ['CurrentPassword', 'NewPassword', 'ConfirmPassword'].map(name => password.elements[name]);
    const match = () => again.setCustomValidity(again.value && again.value !== next.value ? 'The new passwords do not match.' : '');
    next.addEventListener('input', match); again.addEventListener('input', match);
    document.getElementById('account-show-password').addEventListener('change', event =>
      [current, next, again].forEach(field => { field.type = event.target.checked ? 'text' : 'password'; }));
    if (password.querySelector('.account-error')) { password.scrollIntoView?.({ block: 'center' }); current.focus({ preventScroll: true }); }
  }

  // Open spots follow the chosen capacity before it is saved.
  const spots = document.querySelector('[data-open-spots]');
  document.querySelectorAll('.capacity-picker input').forEach(input => input.addEventListener('change', () => { spots.textContent = Math.max(0, Number(input.value) - Number(spots.dataset.active)); }));

  const fields = { Phone: 'Phone', Sex: 'Sex', 'Primary goal': 'Goal', 'Birth date': 'BirthDate', 'Starting weight': 'StartingWeightKg', Height: 'HeightCm',
    'Fitness level': 'FitnessLevel', 'Activity level': 'ActivityLevel', 'Workout location': 'TrainingLocation', 'Workout days': 'TrainingDays', 'Available time': 'SessionMinutes', 'Special diet': 'MedicalDietStatus' };
  document.querySelectorAll('[data-missing-step]').forEach(button => button.addEventListener('click', () => {
    const step = Number(button.dataset.missingStep);
    document.dispatchEvent(new CustomEvent('lift:section', { detail: step > 0 ? 'plan-profile' : 'personal-information' }));
    if (step > 0) document.dispatchEvent(new CustomEvent('lift:profile-step', { detail: step }));
    const area = document.querySelector(step > 0 ? '#profile-wizard' : '#personal-information');
    const field = area?.querySelector(`[name="${fields[button.dataset.missingName]}"]:not([type=hidden])`);
    (field || area)?.scrollIntoView({ block: 'center' });
    field?.focus({ preventScroll: true });
  }));
})();
