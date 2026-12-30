"use strict";
(() => {
  const plans = {
    free: { title: "Your Free journey", summary: "The essentials for building a routine and seeing what you complete.", steps: [
      ["Choose a starting point", "Decide whether you want to move more, eat more consistently, or simply build a routine. Start with a manageable focus that fits your current schedule rather than changing everything at once.", "/Public/LandingPage/assets/lift-direction-start.jpg", "Your first step: choose one habit you can repeat this week."],
      ["Log your activity", "Record workouts and meals in one place as you go through your week. Keeping a record helps you see what you actually did, including the small efforts that are easy to forget.", "/Public/LandingPage/assets/lift-direction-everyday.jpg", "Make it a habit: log your activity while it is still fresh in your mind."],
      ["Look back at your habits", "Use your activity history to notice what helps you stay consistent. Compare busy days with quieter ones and look for a routine you can maintain without specialist support.", "/Public/LandingPage/assets/real-life-progress.jpg", "Look for patterns: which days and activities work best for you?"],
      ["Keep your momentum", "Set your next focus based on what you have completed and what fits your life now. Keep using the tracking tools, or explore a paid plan when you want personalized AI planning and specialist guidance.", "/Public/LandingPage/assets/lift-direction-pace.jpg", "Your next step: repeat what works, then build on it gradually."]
    ]},
    coach: { title: "Your AI + Coach journey", summary: "Personalized planning, then human support for the training side.", steps: [
      ["Set your goal", "Tell LIFT what you want to achieve and where you are starting. Your training goal gives the AI and your coach a shared direction, whether you want to build strength, improve fitness, or establish consistency.", "coach-1.png", "Start here: describe your priority and your current training experience."],
      ["Share your real routine", "Add your available days and time, training space, fitness level, and relevant health considerations. These details help shape a starting routine around the equipment and time you actually have.", "coach-2.png", "Bring the details: your weekly schedule, equipment, and limitations."],
      ["Get an AI starting plan", "LIFT shapes workout and nutrition guidance around the details you shared. Treat the training draft as a starting point to review with your coach before relying on it as your ongoing plan.", "coach-3.png", "What you get: a starting structure to discuss with your coach."],
      ["Choose a coach", "Select an available coach for training guidance and support. Review their specialty and experience so you can choose someone whose approach fits your goal and the kind of help you need.", "coach-4.png", "Your choice: a specialist for the training side of your journey."],
      ["Review and practice", "Your coach can review the training plan, answer questions, and guide the way you perform exercises. Use their feedback and training resources to understand the movements and put the routine into practice.", "coach-5.png", "Ask your coach: exercise technique, suitable alternatives, and training questions."],
      ["Track and adjust", "Record what you complete and revisit the training plan with your coach as your routine changes. Sharing what felt manageable or difficult gives your coach useful context for future training adjustments.", "/Public/LandingPage/assets/lift-move.jpg", "Keep the conversation going: log sessions and share how training feels."]
    ]},
    nutrition: { title: "Your AI + Nutritionist journey", summary: "Personalized planning, then human support for the food side.", steps: [
      ["Set your goal", "Tell LIFT what you want to achieve and what your current routine looks like. Explain where you need support, such as planning regular meals or finding food choices that fit a busy day.", "nutrition-1.png", "Start here: describe your food routine and what you want to improve."],
      ["Share your food context", "Add your schedule, preferences, food habits, and relevant health considerations. Include allergies and practical constraints so your nutritionist has the context needed to review your food guidance.", "nutrition-2.png", "Bring the details: preferences, allergies, meal times, and cooking time."],
      ["Get an AI starting plan", "LIFT shapes workout and nutrition guidance around your context. The nutrition draft is a starting point for discussion; your nutritionist can review it before it becomes your published food plan.", "nutrition-3.png", "What you get: a food-planning starting point for specialist review."],
      ["Choose a nutritionist", "Select an available nutritionist for guidance on the food side of your plan. Explore their specialty and experience, then discuss your goals and the everyday challenges you want help with.", "nutrition-4.png", "Your choice: a specialist focused on your nutrition needs."],
      ["Make it practical", "Review the food plan with your nutritionist and discuss meals that fit your time and preferences. Meal-preparation resources and ingredient questions can help turn the plan into choices you understand and can repeat.", "nutrition-5.png", "Ask your nutritionist: meal ideas, ingredients, and practical substitutions."],
      ["Log and refine", "Record meals and activity, then use your progress to discuss useful food adjustments. Explain what was easy to follow and what was difficult so your nutritionist can review the plan with your real routine in mind.", "/Public/LandingPage/assets/real-life-nutrition.jpg", "Keep it useful: log meals and share what fits your day."]
    ]},
    premium: { title: "Your Premium journey", summary: "AI planning with a coach for training and a nutritionist for food.", steps: [
      ["Define your starting point", "Share your goal and what you would like to change in your routine. Premium brings both training and food support into your journey, so begin with the priorities you want each specialist to understand.", "premium-1.png", "Start here: identify your training and nutrition priorities."],
      ["Bring your day into focus", "Add your schedule, training space, food preferences, and relevant health considerations. A realistic picture of your day helps shape both starting plans around the same time commitments and practical constraints.", "premium-2.png", "Bring the details: equipment, availability, food preferences, and limitations."],
      ["Get AI plan drafts", "LIFT uses your details to prepare a training and nutrition starting point. You can then discuss the workout draft with your coach and the food draft with your nutritionist for review in their respective areas.", "premium-3.png", "What you get: two starting drafts, each with the right specialist to review it."],
      ["Choose your specialists", "Select a coach for training and a nutritionist for food. Review the available specialists and their experience, then use each conversation to explain the kind of support you need in that area.", "premium-4.png", "Your support: a dedicated contact for training and another for nutrition."],
      ["Shape your training", "Your coach reviews the training side and helps you put the exercises into practice. Discuss your schedule, technique questions, and how the sessions feel so the training routine remains practical for you.", "/Public/LandingPage/assets/lift-coach.jpg", "Training focus: exercise guidance, plan review, and workout feedback."],
      ["Shape your nutrition", "Your nutritionist reviews the food side and helps make meals work for your routine. Talk through preferences, preparation time, and ingredient questions to better understand your nutrition plan.", "/Public/LandingPage/assets/lift-nutritionist.jpg", "Nutrition focus: food-plan review and meal choices for everyday life."],
      ["Follow progress together", "Track what you do, message each specialist in their area, and revisit plans when your needs change. Your workout and meal history gives you a place to reflect on both sides of your routine as you move forward.", "premium-5.png", "Stay connected: share training feedback with your coach and meal feedback with your nutritionist."]
    ]}
  };
  const grid = document.getElementById("steps-grid");
  if (!grid) return;
  const cards = [...document.querySelectorAll(".plan-card")];
  function render(key) {
    const plan = plans[key];
    if (!plan) return;
    grid.dataset.plan = key;
    document.getElementById("sequence-title").textContent = plan.title;
    document.getElementById("sequence-summary").textContent = plan.summary;
    grid.replaceChildren(...plan.steps.map(([title, description, image, takeaway], index) => {
      const article = document.createElement("article"); article.className = "step-card";
      const media = document.createElement("div"); media.className = "step-media";
      const img = document.createElement("img"); img.src = image.startsWith('/') ? image : `/Public/HowItWorks/assets/${image}`; img.alt = ""; img.loading = index < 2 ? "eager" : "lazy"; img.decoding = "async";
      const number = document.createElement("span"); number.className = "step-number"; number.textContent = `Step ${index + 1}`;
      media.append(img, number);
      const body = document.createElement("div"); body.className = "step-body";
      const heading = document.createElement("h3"); heading.textContent = title;
      const text = document.createElement("p"); text.textContent = description;
      const note = document.createElement("p"); note.className = "step-takeaway"; note.textContent = takeaway;
      body.append(heading, text, note); article.append(media, body); return article;
    }));
    cards.forEach(card => { const active = card.dataset.plan === key; card.classList.toggle("is-active", active); card.setAttribute("aria-pressed", String(active)); card.querySelector(".plan-action").firstChild.textContent = active ? "Shown below" : "Show steps"; });
  }
  cards.forEach(card => card.addEventListener("click", () => render(card.dataset.plan)));
  const requested = new URLSearchParams(location.search).get("plan");
  render(Object.hasOwn(plans, requested) ? requested : "coach");
})();
