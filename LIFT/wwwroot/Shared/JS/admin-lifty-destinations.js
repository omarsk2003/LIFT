/* Admin-only, fixed destinations. Model output never supplies URLs or selectors. */
((root) => {
  const targets = [
    {key:'promos',page:'Subscriptions',label:'Promo codes',pattern:/promo|coupon|discount|خصم|كوبون/i,selectors:['#promos-title','#promo-list','header']},
    {key:'subscriptions',page:'Subscriptions',label:'Subscription plans',pattern:/subscription|membership|pricing|price|billing|اشتراك|سعر|تسعير/i,selectors:['.admin-table-wrap','table','header','h1']},
    {key:'clients',page:'Clients',label:'Clients',pattern:/client|عميل|عملاء/i,selectors:['table','.admin-table-wrap','header','h1']},
    {key:'specialists',page:'Specialists',label:'Coaches and nutritionists',pattern:/specialist|coach|nutritionist|certificate|مختص|مدرب|اخصائي|شهادة/i,selectors:['table','header','h1']},
    {key:'changes',page:'AdminChanges',label:'Change requests',pattern:/change request|replacement|طلب تغيير|طلبات تغيير/i,selectors:['table','article','header','h1']},
    {key:'admins',page:'AdminAccounts',label:'Admin accounts',pattern:/admin account|administrator|حسابات.*ادمن|مسؤول/i,selectors:['table','header','h1']},
    {key:'support',page:'Support',label:'Support messages',pattern:/support|message|inbox|complaint|دعم|رسائل|رسالة|شكوى/i,selectors:['table','article','header','h1']},
    {key:'appearance',page:'SiteAppearance',label:'Site appearance',pattern:/appearance|branding|logo|theme|homepage|مظهر|شعار|الوان|ألوان/i,selectors:['form','header','h1']},
    {key:'profile',page:'Profile',label:'My profile',pattern:/my profile|my account|password|ملفي|حسابي|كلمة المرور/i,selectors:['form','header','h1']},
    {key:'overview',page:'Index',label:'Overview and statistics',pattern:/overview|dashboard|statistic|analytic|revenue|احصائ|إحصائ|ايراد|إيراد/i,selectors:['.overview-grid','header','h1']}
  ];
  const api={targets,find(text){return targets.filter(x=>x.pattern.test(text)).slice(0,3);}};
  if(typeof module!=='undefined'&&module.exports) module.exports=api;
  else root.LiftyDestinations=api;
})(globalThis);
