/* Only application-owned destinations and selectors can be highlighted. */
((root) => {
  const targets = [
    {key:'meetings',page:'Meetings',label:'Meetings',pattern:/meeting|appointment|session|موعد|مواعيد|اجتماع|جلسة|جلسات/i,selectors:['article','header']},
    {key:'messages',page:'Messages',label:'Messages',pattern:/message|inbox|chat with|رسائل|رسالة|محادثة/i,selectors:['.client-message-thread','.client-messages-layout','form','header']},
    {key:'specialists',page:'Subscription',label:'Assigned specialists',pattern:/specialist|coach|nutritionist|مختص|مدرب|اخصائي|أخصائي/i,selectors:['section[aria-labelledby="specialists-title"]','header']},
    {key:'subscription',page:'Subscription',label:'Subscription',pattern:/subscription|membership|premium|payment|billing|اشتراك|عضوية|دفع/i,selectors:['.membership-current','.subscription-plan-pill','header']},
    {key:'weight',page:'Progress',label:'Record weight',pattern:/(record|add|log|save|enter).{0,30}(weight|measurement)|(weight|measurement).{0,30}(record|add|log|save|enter)|تسجيل.*(وزن|قياس)/i,selectors:['#Form_WeightKg','#add-progress','header'],open:'#add-progress'},
    {key:'progress',page:'Progress',label:'Progress and measurements',pattern:/progress|weight|measurement|body fat|muscle|water|تقدم|وزن|قياس|ماء|عضل|دهون/i,selectors:['.progress-tables','.coach-metrics','header']},
    {key:'workout',page:'Workout',label:'Workout plan',pattern:/workout|exercise|training|sets|reps|تمرين|تمارين|تدريب/i,selectors:['article','header']},
    {key:'nutrition',page:'Nutrition',label:'Nutrition plan',pattern:/nutrition|meal|food|calorie|protein|تغذية|وجبة|وجبات|سعرات|بروتين/i,selectors:['article','header']},
    {key:'profile',page:'Profile',label:'Profile',pattern:/profile|account|goal|height|حساب|ملف|هدف|طول/i,selectors:['#profile-form','form','header']},
    {key:'notifications',page:'Notifications',label:'Notifications',pattern:/notification|alert|اشعار|إشعار|تنبيه/i,selectors:['article','header']},
    {key:'support',page:'Support',label:'Support',pattern:/support|help ticket|complaint|دعم|شكوى/i,selectors:['form','header']}
  ];
  const api={targets,find(text){const found=targets.filter(x=>x.pattern.test(text));return found.filter(x=>x.key!=='progress'||!found.some(t=>t.key==='weight')).slice(0,3);}};
  if(typeof module!=='undefined'&&module.exports) module.exports=api;
  else root.LiftyDestinations=api;
})(globalThis);
