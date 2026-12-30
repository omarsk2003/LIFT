/* Application-owned educational content, independent of AI chat and account actions. */
((root) => {
  const step = (ar, en, selector) => ({ body: [ar, en], selector });
  const guides = {
    index: {
      title: ['الصفحة الرئيسية', 'Your dashboard'],
      description: ['من هون بتشوف ملخص نشاطك وتقدمك، وبتفتح تمارينك ووجباتك وباقي خدمات حسابك.', 'From here, review your activity and progress and open your workouts, meals and account services.'],
      steps: [
        step('راجع آخر وزن مسجل وعدد الأنشطة والتنبيهات غير المقروءة. اضغط على البطاقة لفتح التفاصيل.', 'Review your latest weight, activity count and unread notifications. Select a card for details.', '.coach-metrics'),
        step('من Continue your journey افتح Workout للتمارين، Nutrition للوجبات، Progress لتسجيل تقدمك أو AI assistant للمحادثة.', 'Use Continue your journey to open Workout, Nutrition, Progress or the AI assistant.', '.workspace-actions'),
        step('رسوم الوزن والنشاط بتعرض البيانات اللي سجلتها. إذا ما ظهر رسم، ابدأ بتسجيل قياساتك وأنشطتك.', 'Charts show your recorded weight and activity. Start logging measurements and activity if there is no history yet.', '.dashboard-progress-grid')]
    },
    workout: {
      title: ['صفحة التمارين', 'Your workout page'],
      description: ['هون بتراجع خطة التمرين المنشورة لك وتعليمات المدرب، وبتسجل التمارين اللي خلصتها اليوم.', 'Review your published workout plan and coach guidance, and record exercises completed today.'],
      steps: [
        step('كل تمرين بيعرض اليوم والجولات والعدات والمدة والتعليمات. راجعها قبل ما تبدأ.', 'Review the day, sets, repetitions, duration and instructions before starting each exercise.', '.client-plan-table'),
        step('بعد ما تخلص اضغط Mark complete today. إذا سجلته بالغلط، استخدم Mark incomplete.', 'After finishing, select Mark complete today. Use Mark incomplete to correct an accidental entry.', 'form[action*="TogglePlanItem"]'),
        step('افتح Food & workout calendar لتراجع نشاطك حسب التاريخ. إذا ما عندك خطة منشورة، بتظهر رسالة توضح ذلك.', 'Open Food & workout calendar to review activity by date. A message appears when no published plan is available.', 'a[href*="FoodHistory"]')]
    },
    nutrition: {
      title: ['صفحة التغذية', 'Your nutrition page'],
      description: ['هاي الصفحة لوجبات خطتك المنشورة وتوجيهات أخصائي التغذية، وتسجيل الوجبات اللي أكلتها.', 'Review meals in your published plan, read nutritionist guidance and log meals you eat.'],
      steps: [
        step('راجع سعرات اليوم والبروتين والكربوهيدرات والدهون الموجودة في خطتك.', 'Review your plan’s daily calories, protein, carbohydrates and fat.', '[aria-label="Daily target"]'),
        step('اقرأ تفاصيل الوجبة وبعد ما تاكلها اضغط Log meal today. استخدم Remove from today’s log لتصحيح تسجيل بالغلط.', 'Read the meal details and select Log meal today after eating. Use Remove from today’s log to correct an entry.', 'form[action*="TogglePlanItem"]'),
        step('افتح التقويم لتراجع الوجبات حسب اليوم أو تضيف وجبة من خارج الخطة. إذا ما عندك خطة منشورة، بتظهر رسالة توضح ذلك.', 'Open the calendar to review meals by date or add meals outside your plan. A message appears when no published plan is available.', 'a[href*="FoodHistory"]')]
    },
    progress: {
      title: ['صفحة التقدم والقياسات', 'Progress and measurements'],
      description: ['من هون بتسجل وزنك وقياساتك وملاحظاتك، وبتقارن نتائجك مع الوقت.', 'From here, record weight, measurements and notes, then compare your results over time.'],
      steps: [
        step('مرة بالأسبوع اضغط Add weekly progress، اختار آخر يوم بالأسبوع، وعبّي وزنك وقياساتك أو ملاحظاتك ثم Save progress.', 'Once a week, select Add weekly progress, choose the last day of the week, enter your weight, measurements or notes, then select Save progress.', '#add-progress'),
        step('الجداول بتعرض القياسات السابقة والتغيّر بين القراءات، بناءً على تسجيلاتك.', 'The tables show past measurements and changes between your saved readings.', '.progress-tables')]
    },
    foodhistory: {
      title: ['تقويم الأكل والتمارين', 'Food and workout calendar'],
      description: ['هون بتشوف شو سجلت بكل يوم، وبتقدر تضيف أو تصحح سجل الوجبات والتمارين.', 'Review daily records and add or correct food and workout entries.'],
      steps: [
        step('اختار تاريخ من التقويم. العلامات بتساعدك تعرف الأيام اللي فيها تسجيلات.', 'Select a date. Calendar markers indicate days with saved entries.', '.history-calendar'),
        step('راجع الوجبات والأنشطة لليوم المحدد قبل إضافة تسجيل جديد أو تعديل تسجيل موجود.', 'Review meals and activities for the selected date before adding or editing a record.', '.history-grid'),
        step('استخدم نموذج الوجبة أو التمرين وسجل الكمية أو الأداء الفعلي والتاريخ الصحيح ثم احفظ.', 'Use the meal or workout form to enter the actual amount or performance and the correct date, then save.', '.history-form')]
    },
    subscription: {
      title: ['صفحة الاشتراك', 'Your subscription'],
      description: ['هون بتعرف خطتك الحالية، بتقارن الباقات وبتشوف المختصين المرتبطين بحسابك.', 'Check your current plan, compare memberships and review your assigned specialists.'],
      steps: [
        step('اسم خطتك ظاهر بالأعلى. قارن أسعار ومزايا الباقات، وExplore specialists بيفتح اختيار المختصين للباقات المدفوعة.', 'Your current plan appears at the top. Compare prices and features; Explore specialists opens selection for paid plans.', '[aria-labelledby="plans-title"]'),
        step('Assigned specialists بيعرض فريقك الحالي. إذا طلب التغيير متاح، اكتب السبب وأرسل الطلب.', 'Assigned specialists shows your current team. If a change request is available, enter a reason and submit it.', '[aria-labelledby="specialists-title"]'),
        step('للإلغاء افتح Cancel my subscription واكتب السبب ثم أكد. الإلغاء فوري وبرجعك للخطة المجانية وبينهي وصول المختصين، بدون استرداد الدفعات السابقة.', 'Open Cancel my subscription, enter a reason and confirm. Cancellation immediately returns you to Free and ends specialist access, without refunding previous payments.', '.lift-popup-host:has(form[action*="CancelSubscription"]) > .lift-popup-trigger, details:has(form[action*="CancelSubscription"]) > summary'),
        step('افتح View payment history & invoices لمراجعة الدفعات وتنزيل التقرير الكامل.', 'Open View payment history & invoices to review payments and download the full report.', 'a[href*="Billing"]')]
    },
    billing: {
      title: ['المدفوعات والفواتير', 'Billing and invoices'],
      description: ['بتجمع سجل اشتراكاتك ودفعاتك وفواتيرك، مع إجماليات الدفعات المكتملة حسب العملة.', 'Review subscription history, transactions and invoices, with confirmed payment totals by currency.'],
      steps: [
        step('راجع حالة وتاريخ ومبلغ وطريقة كل دفعة. الدفعات المعلقة والفاشلة ما بتنحسب ضمن إجمالي المدفوع.', 'Check each payment’s status, date, amount and method. Pending and failed payments are excluded from confirmed totals.', '.billing-table-wrap'),
        step('Download PDF بينزّل فاتورة الدفعة المحددة إذا كانت محفوظة.', 'Download PDF saves the individual payment invoice when one is available.', 'a[href*="DownloadInvoice"]'),
        step('الزر أسفل الصفحة بينزل PDF بكل الدفعات السابقة من جميع صفحات السجل، مع تفاصيل العمليات والإجماليات.', 'The bottom button downloads a PDF of every past transaction across all history pages, including details and totals.', 'a[href*="DownloadPaymentReport"]')]
    },
    messages: {
      title: ['صفحة الرسائل', 'Your messages'],
      description: ['هاي الصفحة للتواصل مع المختصين ودعم الإدارة من المحادثات المتاحة بحسابك.', 'Contact specialists and admin support through the conversations available to your account.'],
      steps: [
        step('اختار الشخص من قائمة Conversations حتى تفتح الرسائل بينكم.', 'Choose a person in Conversations to open your message history.', '.messenger-sidebar'),
        step('راجع الرسائل ثم اكتب ردك وأرسله من المحادثة المفتوحة. إذا ما في محادثات، الصفحة بتوضح ذلك.', 'Review the messages, then write and send your reply. The page indicates when no conversations are available.', '.messenger-main')]
    },
    meetings: {
      title: ['صفحة المواعيد', 'Your meetings'],
      description: ['بتعرض مواعيد المختصين وتفاصيلها وحالة كل موعد.', 'Review specialist meetings, details and the status of each appointment.'],
      steps: [
        step('راجع اسم المختص والموضوع والوقت والمدة وحالة الموعد قبل الرد.', 'Check the specialist, topic, time, duration and status before responding.', 'article'),
        step('إذا الموعد بانتظار ردك ولسه ما بدأ، بتقدر تقبله أو ترفضه. الخيارات بتظهر حسب حالة الموعد.', 'Accept or decline a future pending proposal. Available actions depend on the meeting’s status.', 'form[action*="DecideMeeting"]'),
        step('إذا القائمة فاضية، ما في مواعيد معروضة حاليًا. تواصل مع مختصك من الرسائل إذا احتجت موعد.', 'An empty list means no meetings are displayed yet. Contact your specialist in Messages if you need an appointment.')]
    },
    profile: {
      title: ['ملفك الشخصي', 'Your profile'],
      description: ['هون بتحفظ هدفك وبياناتك وتفضيلاتك اللي بيستخدمها LIFT لتخصيص خططك.', 'Save the goals, details and preferences LIFT uses to personalize your plans.'],
      steps: [
        step('ابدأ بهدفك وكمل خطوات النموذج. راجع القيم والوحدات واختار المعلومات اللي بتوصف وضعك الحالي.', 'Start with your goal and complete each form step. Check units and enter details that describe your current situation.', '#profile-wizard'),
        step('راجع واحفظ من زر الحفظ. تعديل معلومات مرتبطة بالخطة ممكن يحتاج مراجعة خطة محدثة.', 'Review and use the form’s save action. Changing plan-related details may require an updated plan review.')]
    },
    aiassistant: {
      title: ['مساعد Lifty', 'The full Lifty assistant'],
      description: ['هاي صفحة المحادثة لأسئلتك عن خطتك وتقدمك وطلبات الخطط المتاحة باشتراكك.', 'Ask about your plan and progress, or request plans included in your membership.'],
      steps: [
        step('إذا مطلوب إكمال الملف أو اختيار خطة، اتبع الرابط الظاهر أولًا. غير هيك، اكتب سؤالك في المحادثة.', 'If asked to complete your profile or choose a plan, follow the displayed link first. Otherwise enter your question in the conversation.'),
        step('بتقدر تبدأ محادثة جديدة أو تفتح السجل، وخيار طلب الخطة بيظهر حسب اشتراكك.', 'Start a new conversation or open history. The plan request option depends on your membership.', '.ai-toolbar'),
        step('تابع حالة طلب الخطة من زر Request a plan. لما تصبح جاهزة، افتح المعاينة وراجعها قبل القبول.', 'Follow your plan request status from Request a plan. When ready, open the preview and review before accepting.', '[data-ai-open="ai-plan-dialog"]')]
    },
    notifications: {
      title: ['صفحة التنبيهات', 'Your notifications'],
      description: ['هون بتلاقي تحديثات حسابك والخطط والمواعيد والطلبات.', 'Find account updates about plans, meetings and requests.'],
      steps: [step('راجع عنوان التنبيه وتاريخه وافتح رابطه إذا موجود. استخدم خيارات القراءة المعروضة لتنظيم تنبيهاتك.', 'Read each notification and its date, open its link when available, and use the displayed read controls to manage your notifications.')]
    },
    specialists: {
      title: ['اختيار المختصين', 'Choose your specialists'],
      description: ['بتساعدك تختار المختصين المناسبين للباقة اللي اخترتها.', 'Choose specialists for the membership plan you selected.'],
      steps: [step('اقرأ ملف المختص وتخصصه وتوفره، وحدد الاختيارات المطلوبة. راجع تفاصيل الباقة والدفع قبل التأكيد.', 'Review specialist profiles, specialties and availability, then make the required selections. Check plan and payment details before confirming.')]
    },
    invoice: {
      title: ['تفاصيل الفاتورة', 'Invoice details'],
      description: ['هاي فاتورة دفعة محددة، وبتوضح مبلغها وطريقة الدفع ومرجع العملية.', 'Review one payment’s receipt, amount, payment method and transaction reference.'],
      steps: [step('راجع الخطة والتاريخ والمبلغ والعملة، ونزّل PDF إذا كان متاحًا. ارجع لصفحة Billing لعرض سجل المدفوعات الكامل.', 'Check the plan, date, amount and currency, then download a PDF if available. Return to Billing for the full payment history.')]
    },
    support: {
      title: ['صفحة الدعم', 'Support'],
      description: ['استخدمها لشرح مشكلة بتواجهك في الموقع وإرسالها لفريق الدعم.', 'Describe a problem with the site and send it to support.'],
      steps: [step('اكتب عنوان مختصر ووصف للخطوات اللي ظهرت فيها المشكلة، وراجع المعلومات ثم أرسل الطلب من النموذج.', 'Enter a short subject and describe the steps leading to the issue. Review your details, then submit the form.', 'form')]
    }
  };
  const fallback = {
    title: ['دليلك في LIFT', 'Your LIFT page guide'],
    description: ['عنوان الصفحة بيوضح القسم الحالي، والقائمة الجانبية بتنقلك بين خدمات حسابك.', 'The page heading identifies your current section. Use the sidebar to move between account services.'],
    steps: [step('اقرأ وصف الصفحة والتعليمات، ثم استخدم الخيارات المناسبة. للمساعدة الإضافية افتح الرسائل أو الدعم من القائمة.', 'Read the page description and instructions, then use the relevant controls. For further help, open Messages or Support from the menu.')]
  };
  const importantPages = ['index', 'workout', 'nutrition', 'foodhistory', 'progress', 'aiassistant', 'subscription', 'billing'];
  const api = { guides, importantPages, forPath(path) {
    const parts = path.toLowerCase().split('/').filter(Boolean);
    const client = parts.indexOf('client');
    return client >= 0 ? guides[parts[client + 1] || 'index'] || fallback : fallback;
  } };
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
  else root.LiftyPageGuides = api;
})(globalThis);
