(() => {
  const form = document.getElementById('profile-wizard');
  if (!form) return;
  let step = 1;
  const panels = [...form.querySelectorAll('[data-step]')];
  const back = document.getElementById('profile-back');
  const next = document.getElementById('profile-next');
  const finish = document.getElementById('profile-finish');
  const later = document.getElementById('profile-later');
  const complete = document.getElementById('complete-onboarding');
  const review = document.getElementById('profile-review');
  const field = name => form.elements.namedItem(name);
  function conditional() {
    const health = field('HealthLimitationsStatus').value === 'has';
    const allergy = field('FoodAllergyStatus').value === 'has';
    document.getElementById('health-details').hidden = !health;
    document.getElementById('allergy-details').hidden = !allergy;
    field('InjuryDetails').required = health;
    field('FoodAllergies').required = allergy;
  }
  function answer(name) {
    if (name === 'TrainingDays') return [...form.querySelectorAll('[name="TrainingDays"]:checked')]
      .map(x => x.parentElement.textContent.trim()).join(', ') || 'None';
    return field(name)?.value?.trim() || 'Not provided';
  }
  function summarize() {
    review.replaceChildren();
    for (const [title, name] of [['Goal', 'Goal'], ['Goal details', 'GoalNote'], ['Birth date', 'BirthDate'],
      ['Weight (kg)', 'StartingWeightKg'], ['Height (cm)', 'HeightCm'], ['Fitness level', 'FitnessLevel'],
      ['Activity level', 'ActivityLevel'], ['Workout location', 'TrainingLocation'], ['Workout days', 'TrainingDays'],
      ['Available minutes', 'SessionMinutes'], ['Training time', 'PreferredTrainingTime'], ['Sleep hours', 'SleepHours'],
      ['Cooking frequency', 'CookingStyle'], ['Schedule', 'ScheduleNotes'], ['Health limitations', 'HealthLimitationsStatus'],
      ['Injury details', 'InjuryDetails'], ['Restricted movements', 'RestrictedMovements'], ['Health instructions', 'HealthInstructions'],
      ['Other health notes', 'HealthNotes'], ['Food habits', 'FoodHabits'], ['Dietary preferences', 'DietaryPreferences'],
      ['Avoided foods', 'AvoidedFoods'], ['Food allergies', 'FoodAllergyStatus'], ['Allergen details', 'FoodAllergies']]) {
      const dt = document.createElement('dt'); dt.textContent = title;
      const dd = document.createElement('dd'); dd.textContent = answer(name);
      review.append(dt, dd);
    }
  }
  function show() {
    panels.forEach(panel => { panel.hidden = Number(panel.dataset.step) !== step; });
    document.getElementById('profile-step-label').textContent = `Step ${step} of 4`;
    back.hidden = step === 1; next.hidden = step === 4;
    finish.hidden = step !== 4; later.hidden = step === 4;
    if (step === 4) summarize();
  }
  function validCurrent() {
    for (const input of panels[step - 1].querySelectorAll('input, select, textarea')) {
      if (!input.checkValidity()) { input.reportValidity(); return false; }
    }
    return true;
  }
  next.addEventListener('click', () => { if (validCurrent()) { step++; show(); } });
  back.addEventListener('click', () => { step--; show(); });
  finish.addEventListener('click', event => {
    for (let index = 0; index < 4; index++) {
      step = index + 1; show();
      if (!validCurrent()) { event.preventDefault(); return; }
    }
    complete.value = 'true';
  });
  later.addEventListener('click', () => { complete.value = 'false'; });
  form.querySelectorAll('[data-conditional]').forEach(x => x.addEventListener('change', conditional));
  conditional(); show();
})();

// Workout days: day chips plus an "All days" switch. The switch has no name, so it is never submitted.
(() => {
  const days = [...document.querySelectorAll('#profile-wizard [name="TrainingDays"]')];
  const fieldset = days[0]?.closest('fieldset');
  if (!fieldset) return;
  fieldset.classList.add('day-picker');
  const all = document.createElement('input');
  all.type = 'checkbox';
  const label = document.createElement('label');
  label.className = 'day-picker-all';
  label.append(all, 'All days');
  fieldset.querySelector('legend').after(label);
  const sync = () => {
    const count = days.filter(day => day.checked).length;
    all.checked = count === days.length;
    all.indeterminate = count > 0 && count < days.length;
  };
  all.addEventListener('change', () => {
    days.forEach(day => { day.checked = all.checked; });
    days[0].dispatchEvent(new Event('change', { bubbles: true }));
  });
  days.forEach(day => day.addEventListener('change', sync));
  sync();
})();
