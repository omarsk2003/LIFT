(() => {
  const form = document.getElementById('profile-wizard');
  if (!form) return;
  let step = 1;
  const panels = [...form.querySelectorAll('[data-step]')];
  const tabs = [...form.querySelectorAll('[data-go-step]')];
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
  // Pregnancy and breastfeeding are asked only when they can apply; the medical diet is asked for everyone.
  const wordings = [...form.querySelectorAll('[data-male]')].map(node => ({ node, all: node.textContent, male: node.dataset.male }));
  const dietQuestion = () => field('Sex').value === 'male' ? 'Are you on a medical diet?' : 'Are you pregnant, breastfeeding, or on a medical diet?';
  let askedAsMale = false;
  function dietWording() {
    const male = field('Sex').value === 'male';
    if (male === askedAsMale) return;
    askedAsMale = male;
    for (const { node, all, male: text } of wordings) node.textContent = male ? text : all;
  }
  function sexChanged() {
    const wasMale = askedAsMale;
    dietWording();
    // An answer to the other question may no longer be true: "yes" could have meant pregnancy, and "no" did not cover it.
    const stale = form.querySelector(`[name="MedicalDietStatus"][value="${wasMale ? 'none' : 'has'}"]`);
    if (wasMale !== askedAsMale && stale.checked) stale.checked = false;
  }
  function answer(name) {
    if (name === 'TrainingDays') return [...form.querySelectorAll('[name="TrainingDays"]:checked')]
      .map(x => x.parentElement.textContent.trim()).join(', ') || 'None';
    if (['HealthLimitationsStatus', 'FoodAllergyStatus', 'MedicalDietStatus'].includes(name))
      return form.querySelector(`[name="${name}"]:checked`)?.closest('label')?.textContent.trim() || 'Not provided';
    const control = field(name);
    return (control?.tagName === 'SELECT' && control.value ? control.selectedOptions[0].textContent : control?.value)?.trim() || 'Not provided';
  }
  function summarize() {
    review.replaceChildren();
    for (const [title, name] of [['Goal', 'Goal'], ['Goal details', 'GoalNote'], ['Sex', 'Sex'], ['Birth date', 'BirthDate'],
      ['Weight (kg)', 'StartingWeightKg'], ['Height (cm)', 'HeightCm'], ['Fitness level', 'FitnessLevel'],
      ['Activity level', 'ActivityLevel'], ['Workout location', 'TrainingLocation'], ['Workout days', 'TrainingDays'],
      ['Available minutes', 'SessionMinutes'], ['Training time', 'PreferredTrainingTime'], ['Sleep hours', 'SleepHours'],
      ['How often do you cook?', 'CookingStyle'], ['What are your work or study hours?', 'ScheduleNotes'], ['Does an injury or health condition limit your movement?', 'HealthLimitationsStatus'],
      ['Injury details', 'InjuryDetails'], ['Restricted movements', 'RestrictedMovements'], ['Health instructions', 'HealthInstructions'],
      [dietQuestion(), 'MedicalDietStatus'], ['Anything else about your health we should know?', 'HealthNotes'], ['What does a typical day of eating look like?', 'FoodHabits'], ['What type of food do you prefer?', 'DietaryPreferences'],
      ['Which foods do you dislike or choose to avoid?', 'AvoidedFoods'], ['Do you have any food allergies?', 'FoodAllergyStatus'], ['Allergen details', 'FoodAllergies']]) {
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
    tabs.forEach(tab => { if (Number(tab.dataset.goStep) === step) tab.setAttribute('aria-current', 'step'); else tab.removeAttribute('aria-current'); });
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
  // Moving forward still checks the current step, so an invalid answer is never left behind.
  tabs.forEach(tab => tab.addEventListener('click', () => {
    const target = Number(tab.dataset.goStep);
    if (target <= step || validCurrent()) { step = target; show(); }
  }));
  document.addEventListener('lift:profile-step', event => { step = event.detail; show(); });
  later.addEventListener('click', () => { complete.value = 'false'; });
  form.querySelectorAll('[data-conditional]').forEach(x => x.addEventListener('change', conditional));
  field('Sex').addEventListener('change', sexChanged);
  dietWording(); conditional(); show();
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
