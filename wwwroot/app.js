// New Trina ERP analytics frontend

function resolveApiBaseUrl() {
    const urlParams = new URLSearchParams(window.location.search);
    if (urlParams.has('reset-api')) localStorage.removeItem('ENTERPRISE_API_URL');
    const queryApi = urlParams.get('api');
    if (queryApi) {
        const cleaned = queryApi.replace(/\/+$/, '');
        localStorage.setItem('ENTERPRISE_API_URL', cleaned);
        return cleaned.endsWith('/api') ? cleaned : `${cleaned}/api`;
    }
    const storedApi = localStorage.getItem('ENTERPRISE_API_URL');
    if (storedApi) return storedApi.endsWith('/api') ? storedApi : `${storedApi}/api`;
    if (window.API_BASE_URL || window.__API_BASE_URL__) {
        const envApi = (window.API_BASE_URL || window.__API_BASE_URL__).replace(/\/+$/, '');
        return envApi.endsWith('/api') ? envApi : `${envApi}/api`;
    }
    const isLocal = window.location.hostname === 'localhost' || window.location.hostname === '127.0.0.1' || window.location.hostname === '::1';
    const isTunnel = window.location.hostname.includes('devtunnels.ms') || window.location.hostname.includes('ngrok') || window.location.hostname.includes('trycloudflare.com') || window.location.hostname.endsWith('.loca.lt');
    const isLocalNetwork = /^192\.168\./.test(window.location.hostname) || /^10\./.test(window.location.hostname);
    if (isLocal || isTunnel || isLocalNetwork) return `${window.location.origin}/api`;
    return "https://enterprise-erp-api.runasp.net/api";
}

const API_URL = resolveApiBaseUrl();

// ============================================================================
// AUTHENTICATED SESSION, BRANCH CONTEXT & API TRANSPORT
// ============================================================================
const SESSION_STORAGE_KEY = 'ERP_SESSION_V1';
const BRANCH_STORAGE_KEY = 'ERP_ACTIVE_BRANCH_ID';
const ROLE_TITLES = {
    'Admin': 'Administrator · Full access',
    'Accountant': 'Accountant · Finance and reports',
    'Sales': 'Sales · Customers and invoices',
    'Warehouse': 'Warehouse · Inventory and operations',
    'User': 'Standard user · Limited access',
    'PlatformSuperAdmin': 'Platform Super Administrator'
};

const ENGLISH_UI_TEXT = new Map(Object.entries({
    'شركة نيو ترينا': 'New Trina Company',
    'مدير النظام': 'System Administrator',
    'شركة نيو ترينا • نظام تخطيط موارد المؤسسات المتكامل': 'New Trina Company · Integrated ERP Platform',
    'تسجيل الدخول الآمن للموظفين والإدارة (RBAC)': 'Secure employee and administrator sign-in (RBAC)',
    'بيانات الدخول غير صحيحة': 'The username or password is incorrect.',
    'اسم المستخدم (Username)': 'Username',
    'كلمة المرور (Password)': 'Password',
    'دخول إلى النظام': 'Sign in',
    'دخول سريع بأدوار جاهزة (Demo):': 'Quick demo sign-in:',
    'مدير النظام (Admin)': 'Administrator (Admin)',
    'محاسب (Accountant)': 'Accountant',
    'مبيعات (Sales)': 'Sales',
    'مستودع (Warehouse)': 'Warehouse',
    'مستخدم قياسي (User)': 'Standard user (User)',
    'البريد الإلكتروني مدعوم أيضاً:': 'Email sign-in is also supported:',
    'باقي الحسابات: accountant / sales / warehouse / user — كلمة المرور تتبع نمط': 'Other demo accounts use the password pattern',
    'شركة نيو ترينا • Multi-Currency ERP': 'New Trina Company · Multi-Currency ERP',
    'كل الأقسام': 'All Modules',
    'نظرة عامة': 'Overview',
    'لوحة القيادة الرئيسية': 'Executive Dashboard',
    'فاتورة جديدة': 'New Invoice',
    'قيد متزن': 'Balanced Entry',
    'كل الفروع': 'All Branches',
    'مستخدم': 'User',
    'خروج': 'Sign Out',
    'متصل': 'Connected',
    'لوحة القيادة': 'Dashboard',
    'اختر الوحدة أو التقرير للانتقال المباشر بضغطة واحدة (اختصار: Ctrl + K)': 'Choose a module or report. Shortcut: Ctrl + K',
    'لوحة التحكم والأداء العام': 'Dashboard & Performance',
    'مؤشرات تنفيذية واتجاهات وتقارير الفروع': 'Executive KPIs, trends, and branch reports',
    'المحاسبة المالية والتقارير': 'Accounting & Reports',
    'المالية والقوائم المالية': 'Finance & Statements',
    'ميزان المراجعة والدخل والميزانية': 'Trial balance, income statement, and balance sheet',
    'شجرة الحسابات المتطورة': 'Chart of Accounts',
    'بحث وتوسيع وإدارة الحسابات والأرصدة': 'Search, expand, and manage accounts and balances',
    'المحاسبة والقيود اليومية': 'Accounting & Journal Entries',
    'قيود متزنة وسندات واعتماد وعكس': 'Balanced journals, vouchers, posting, and reversals',
    'ميزان المراجعة': 'Trial Balance',
    'الأرصدة الافتتاحية وحركة الفترة المتزنة': 'Opening balances and balanced period activity',
    'قائمة الدخل': 'Income Statement',
    'الإيرادات، التكاليف، ومجمل وصافي الربح': 'Revenue, costs, gross profit, and net income',
    'الميزانية العمومية': 'Balance Sheet',
    'الأصول والالتزامات وحقوق الملكية': 'Assets, liabilities, and equity',
    'التوقعات المالية': 'Financial Forecasting',
    'الإيرادات والمصروفات وصافي الربح المتوقع': 'Projected revenue, expenses, and net income',
    'المبيعات والفواتير المتقدمة': 'Sales & Invoicing',
    'عروض الأسعار': 'Quotes',
    'إعداد واعتماد عروض العملاء': 'Create and approve customer quotes',
    'أوامر البيع': 'Sales Orders',
    'تأكيد الطلبات والتحويل للفوترة': 'Confirm orders and convert them to invoices',
    'الفواتير المتقدمة': 'Invoices',
    'دورة الفاتورة والمرتجعات والسداد والطباعة': 'Invoice lifecycle, returns, payments, and printing',
    'مرتجعات المبيعات': 'Sales Returns',
    'إشعارات دائنة واسترداد المخزون': 'Credit notes and stock restoration',
    'العملاء والمخزون والمستودعات': 'Customers, Inventory & Warehouses',
    'العملاء والحد الائتماني': 'Customers & Credit Limits',
    'الفئات (VIP/جملة/تجزئة) وكشف الذمم': 'VIP, wholesale, and retail tiers; receivables',
    'المنتجات والمرونة السعرية': 'Products & Flexible Pricing',
    'الأصناف ودرجات الأسعار والعملات': 'Products, price tiers, and currencies',
    'المخازن وربط الفروع': 'Warehouses & Branch Mapping',
    'إدارة الفروع والمخازن الرئيسية': 'Manage branches and primary warehouses',
    'المخزون وحركات الأصناف': 'Inventory & Stock Movements',
    'إدخال وصرف وتحويل بين المستودعات': 'Receive, issue, and transfer between warehouses',
    'مصفوفة الأسعار': 'Pricing Matrix',
    'أسعار حسب الصنف والعميل والفرع والدرجة': 'Prices by product, customer, branch, and tier',
    'الرقابة، المستخدمين، مراكز التكلفة، والإعدادات': 'Administration, Users, Cost Centers & Settings',
    'إدارة المستخدمين': 'User Management',
    'الحسابات والأدوار والصلاحيات (Admin)': 'Accounts, roles, and permissions (Admin)',
    'سجل الرقابة والتدقيق': 'Audit Trail',
    'تتبع كافة العمليات الحساسة والمنفذين': 'Track sensitive actions and operators',
    'مراكز التكلفة': 'Cost Centers',
    'ربط الفواتير والقيود بالفروع والأقسام': 'Assign invoices and journals to branches and departments',
    'إعدادات النظام والهوية': 'System Settings',
    'بيانات New Trina Company والضريبة': 'New Trina Company and tax details',
    'المشتريات والموارد البشرية': 'Purchases & People',
    'المشتريات والموردون': 'Purchases & Suppliers',
    'أوامر الشراء ومعلومات الموردين': 'Purchase orders and supplier records',
    'الموارد البشرية والرواتب': 'Employees & Payroll',
    'ملفات الموظفين وكشوف الرواتب': 'Employee records and payroll runs',
    'استيراد البيانات الخارجية': 'External Data Import',
    'CSV مع معاينة ونتائج لكل صف': 'CSV preview and row-level results',
    'لا توجد وحدات مطابقة لعبارة البحث': 'No modules match your search.',
    'لوحة القيادة التنفيذية — New Trina Company': 'New Trina Company — Executive Dashboard',
    'فاتورة ضريبية / POS': 'Tax Invoice / POS',
    'الأصناف والأسعار': 'Products & Pricing',
    'إجمالي المبيعات (العملة الأساسية)': 'Total Sales (Base Currency)',
    'صافي مجمل الربح (Gross Profit)': 'Gross Profit',
    'بعد خصم تكلفة البضاعة المباعة': 'After cost of goods sold',
    'نسبة هامش الربح (Margin %)': 'Gross Margin',
    'هامش الربح التجاري (ليس كفاءة تشغيلية)': 'Commercial margin; not operational efficiency',
    'ضريبة القيمة المضافة المحصلة': 'VAT Collected',
    'ضريبة محصلة بالعملة الأساسية': 'Tax collected in base currency',
    'المحصل الفعلي (Cash/Bank)': 'Cash and Bank Collected',
    'الذمم المفتوحة قيد التحصيل': 'Open Receivables',
    'عدد المعاملات التجارية': 'Commercial Transactions',
    'صافي الربح المحاسبي (GL)': 'Accounting Net Profit (GL)',
    'تحليل المبيعات حسب العملة (Multi-Currency)': 'Sales by Currency',
    'العملة': 'Currency',
    'الفواتير': 'Invoices',
    'الإجمالي بالعملة': 'Total (Original Currency)',
    'الضريبة': 'Tax',
    'المعادل (KWD)': 'Base Total (KWD)',
    'ترتيب مندوبي المبيعات (Top Salesmen)': 'Sales Representative Leaderboard',
    'الأداء التراكمي': 'Cumulative Performance',
    'المندوب / البائع': 'Representative',
    'المبيعات (KWD)': 'Sales (KWD)',
    'الربح (KWD)': 'Profit (KWD)',
    'الإيرادات والمصروفات وصافي الربح': 'Revenue, Expenses & Net Profit',
    'مقارنة الفروع': 'Branch Comparison',
    'توزيع حالات الفواتير والذمم': 'Invoice and Receivables Status',
    'تنبيهات المخزون المنخفض': 'Low Stock Alerts',
    'عرض المنتجات': 'View Products',
    'أحدث القيود المحاسبية المرحلة': 'Recent Posted Journal Entries',
    'دفتر اليومية': 'Journal Ledger',
    'أحدث الفواتير والمعاملات': 'Recent Invoices and Transactions',
    'آخر ست فواتير ضمن نطاق الفرع الحالي': 'Latest six invoices in the selected branch',
    'عرض الكل': 'View All',
    'رقم المستند': 'Document Number',
    'العميل': 'Customer',
    'التاريخ': 'Date',
    'الإجمالي': 'Total',
    'السداد': 'Payment',
    'الحالة': 'Status',
    'تصدير CSV': 'Export CSV',
    'إصدار فاتورة': 'Create Invoice',
    'جميع أنواع المستندات': 'All Document Types',
    'جميع الحالات': 'All Statuses',
    'النوع': 'Type',
    'العميل والتصنيف': 'Customer and Tier',
    'شروط الدفع': 'Payment Terms',
    'الإجمالي والمتبقي': 'Total and Balance',
    'الإجراءات': 'Actions',
    'عرض شجري': 'Tree View',
    'عرض جدولي': 'Table View',
    'إضافة حساب': 'Add Account',
    'جميع فئات الحسابات': 'All Account Types',
    'أصول (Assets)': 'Assets',
    'التزامات (Liabilities)': 'Liabilities',
    'حقوق ملكية (Equity)': 'Equity',
    'إيرادات (Revenue)': 'Revenue',
    'مصروفات وتكاليف (Expenses)': 'Expenses',
    'كود الحساب': 'Account Code',
    'اسم الحساب بالعربية': 'Account Name',
    'الاسم بالإنجليزية': 'English Name',
    'الطبيعة': 'Normal Balance',
    'الحالة والترحيل': 'Status and Posting',
    'التقارير والقوائم المالية المعتمدة': 'Financial Statements',
    'ميزان المراجعة (Trial Balance)': 'Trial Balance',
    'قائمة الدخل (Income Statement)': 'Income Statement',
    'الميزانية العمومية (Balance Sheet)': 'Balance Sheet',
    'الفترة المالية:': 'Reporting Period:',
    'إلى': 'To',
    'تحديث التقرير': 'Refresh Report',
    'طباعة التقرير': 'Print Report',
    'رقم الحساب': 'Account Number',
    'اسم الحساب المحاسبي': 'Account Name',
    'الرصيد الافتتاحي (مدين/دائن)': 'Opening Balance (Dr/Cr)',
    'حركة الفترة (مدين)': 'Period Debit',
    'حركة الفترة (دائن)': 'Period Credit',
    'الرصيد الختامي الصافي': 'Net Closing Balance',
    'متزن': 'Balanced',
    'إجمالي الإيرادات (Revenues)': 'Total Revenue',
    'تكلفة البضاعة المباعة (COGS)': 'Cost of Goods Sold (COGS)',
    'مجمل الربح (Gross Profit)': 'Gross Profit',
    'صافي الدخل التشغيلي (Net Income)': 'Net Income',
    'المنتجات': 'Products',
    'فواتير المبيعات': 'Sales Invoices',
    'اختر الفرع': 'Select Branch',
    'المستودع': 'Warehouse',
    'حجم الدفعة (1–100)': 'Batch Size (1–100)',
    'ملف CSV / JSON': 'CSV / JSON File',
    'بيانات اختبار مترابطة': 'Interconnected Sample Data',
    'إنشاء بيانات الاختبار': 'Generate Sample Data',
    'تنزيل 500 حركة CSV': 'Download 500-Row Sample CSV',
    'تنزيل قالب CSV': 'Download CSV Template',
    'معاينة والتحقق': 'Preview and Validate',
    'بدء الاستيراد': 'Start Import',
    'رقم الصف': 'Row',
    'النتيجة': 'Result',
    'التفاصيل': 'Details',
    'إضافة مستخدم': 'Add User',
    'مصفوفة صلاحيات الأدوار': 'Role Permission Matrix',
    'اسم المستخدم': 'Username',
    'البريد الإلكتروني': 'Email',
    'الاسم الكامل': 'Full Name',
    'الصلاحية (Role)': 'Role',
    'الفروع المسموحة': 'Allowed Branches',
    'صلاحيات الوحدات والإجراءات': 'Module and Action Permissions',
    'حفظ المصفوفة': 'Save Permission Matrix',
    'الوحدة': 'Module',
    'الإجراء': 'Action',
    'إضافة منتج': 'Add Product',
    'كود الصنف (SKU)': 'SKU',
    'اسم المنتج': 'Product Name',
    'سعر التجزئة': 'Retail Price',
    'التكلفة': 'Cost',
    'إضافة مستودع': 'Add Warehouse',
    'اسم المستودع': 'Warehouse Name',
    'الفرع': 'Branch',
    'تحديث البيانات': 'Refresh Data',
    'تسجيل الحركة': 'Record Movement',
    'إضافة عميل': 'Add Customer',
    'اسم العميل': 'Customer Name',
    'التصنيف': 'Tier',
    'الهاتف': 'Phone',
    'الحد الائتماني': 'Credit Limit',
    'إلغاء': 'Cancel',
    'حفظ الإعدادات': 'Save Settings',
    'حفظ المستخدم': 'Save User',
    'حفظ المنتج': 'Save Product',
    'حفظ العميل': 'Save Customer',
    'حفظ المستودع': 'Save Warehouse',
    'مراكز التكلفة (Cost Centers)': 'Cost Centers',
    'تنسيق A4 رسمي': 'A4 Document',
    'إيصال حراري 80mm': '80 mm Thermal Receipt',
    'طباعة الآن': 'Print Now',
    'إغلاق': 'Close',
    'ذكاء الأعمال القيادي: صافي المبيعات بالعملة الأساسية (KWD)، الهوامش الربحية، ضريبة القيمة المضافة، وأداء مندوبي المبيعات': 'Executive business intelligence: net sales in KWD, margins, VAT, and sales representative performance',
    'قيد يومية': 'Journal Entry',
    '0 فاتورة نشطة': '0 active invoices',
    'فعلي تاريخي مع إسقاط الشهر القادم': 'Historical actuals with a projection for next month',
    'الإيراد والمصروف — أحدث شهر فعلي': 'Revenue and Expenses — Latest Actual Month',
    'يعرض تصنيف الفترة من بيانات دفتر اليومية.': 'Period classification is based on posted journal entries.',
    'دورة المبيعات والفواتير المتقدمة': 'Sales and Invoicing Lifecycle',
    'عرض سعر ← أمر بيع ← فاتورة مبيعات ضريبية ← إشعار دائن (مرتجع) مع ضبط الائتمان والمخزون': 'Quote → Sales Order → Tax Invoice → Credit Note, with credit and inventory controls',
    'عرض سعر': 'Quote',
    'أمر بيع': 'Sales Order',
    'فواتير مبيعات (Invoices)': 'Sales Invoices',
    'عروض أسعار (Quotations)': 'Quotes',
    'أوامر بيع (Sales Orders)': 'Sales Orders',
    'إشعارات دائنة / مرتجع (Credit Notes)': 'Credit Notes / Returns',
    'مدفوعة بالكامل (Paid)': 'Paid',
    'مسددة جزئياً (Partially Paid)': 'Partially Paid',
    'صادرة ومعتمدة (Issued)': 'Issued',
    'مؤكدة (Confirmed)': 'Confirmed',
    'مسودة (Draft)': 'Draft',
    'مرتجعة / ملغاة (Returned)': 'Returned / Voided',
    'دليل وشجرة الحسابات (Chart of Accounts)': 'Chart of Accounts',
    'الهيكل المحاسبي الهرمي: أصول، التزامات، حقوق ملكية، إيرادات، تكلفة مبيعات، ومصروفات': 'Hierarchical ledger: assets, liabilities, equity, revenue, cost of sales, and expenses',
    'ميزان المراجعة بالمجاميع والأرصدة وقائمة الدخل (الأرباح والخسائر) وفق الفترة المحددة': 'Trial balance and income statement for the selected reporting period',
    'الإجمالي العام لميزان المراجعة': 'Trial Balance Total',
    '0.00 ج.م': '0.00 KWD',
    'هامش: 0%': 'Margin: 0%',
    'إجمالي المصروفات التشغيلية (Operating Expenses):': 'Total Operating Expenses:',
    'بنود الإيرادات (Revenues)': 'Revenue Items',
    'تكاليف البضاعة المباعة (COGS)': 'Cost of Goods Sold (COGS)',
    'المصروفات التشغيلية (Expenses)': 'Operating Expenses',
    'الميزانية العمومية كما في تاريخ:': 'Balance Sheet as of:',
    'متزنة': 'Balanced',
    'إجمالي الأصول (Assets)': 'Total Assets',
    'إجمالي الالتزامات (Liabilities)': 'Total Liabilities',
    'حقوق الملكية (Equity)': 'Equity',
    'الأصول (Assets)': 'Assets',
    'الجملة / الخاص': 'Wholesale / Special',
    'الحد الأدنى': 'Minimum',
    'الموقع / العنوان': 'Location / Address',
    'اختر المستودع': 'Select Warehouse',
    'الصنف': 'Product',
    'الكمية': 'Quantity',
    'المرجع': 'Reference',
    'عند اختيار فرع، تظهر الأسعار العامة وأسعار ذلك الفرع. تعرض خيارات الفرع فقط الفروع المصرح بها.': 'Selecting a branch shows global and branch-specific prices. Only authorized branches are listed.',
    'الدرجة': 'Tier',
    'توقعات شهرية للإيرادات والمصروفات وصافي الربح مستندة إلى القيود المرحلة، مع تطبيق نطاق الفرع المحدد.': 'Monthly revenue, expense, and net profit forecasts from posted journals, scoped to the selected branch.',
    'تحديث': 'Refresh',
    'البريد': 'Email',
    '— عند الإيقاف تحفظ الحركات/الفواتير التاريخية دون تغيير الكميات الحالية. يتطلب هذا الخيار صلاحية مدير النظام.': '— When disabled, historical movements and invoices are imported without changing current stock. Administrator access is required.',
    'ينشئ مرة واحدة فرعاً ومخزناً وعملاء ومنتجات وأسعاراً وموردين وموظفين وفواتير وحركات مخزون وقيوداً متوازنة. هذه سجلات فعلية في قاعدة البيانات ومخصصة للاختبار.': 'Creates one linked sample branch, warehouse, customers, products, prices, suppliers, employees, invoices, stock movements, and balanced journal entries. These are persistent test records.',
    'اختر الملف ثم اعرض المعاينة قبل الاستيراد.': 'Choose a file and preview it before importing.',
    'رقم الهاتف': 'Phone',
    'العنوان': 'Address',
    'تاريخ الإنشاء': 'Created',
    'التغييرات تطبق من الخادم، وتظل قيود الفروع والتحقق الخاص بالعمليات مفعلة.': 'Changes are enforced by the server; branch and workflow authorization remains active.',
    'إصدار مستند تجاري ونقطة بيع (POS & Tax Invoice)': 'Commercial Document and Point of Sale',
    'نوع المستند *': 'Document Type *',
    'فاتورة مبيعات ضريبية (Invoice)': 'Tax Invoice',
    'عرض أسعار تجاري (Quotation)': 'Quote',
    'أمر بيع وتجهيز (Sales Order)': 'Sales Order',
    'إشعار دائن / مرتجع (Credit Note)': 'Credit Note / Return',
    'العميل *': 'Customer *',
    '-- اختر العميل --': '-- Select Customer --',
    'مندوب المبيعات (Salesman)': 'Sales Representative',
    '-- الموظف الحالي --': '-- Current User --',
    'المستودع للصرف *': 'Fulfillment Warehouse *',
    'مركز التكلفة': 'Cost Center',
    'العملة (Currency)': 'Currency',
    'KWD (دينار كويتي)': 'KWD',
    'SAR (ريال سعودي)': 'SAR',
    'EGP (جنيه مصري)': 'EGP',
    'USD (دولار أمريكي)': 'USD',
    'سعر الصرف (إلى KWD)': 'Exchange Rate (to KWD)',
    'نسبة الضريبة (VAT %)': 'Tax Rate (VAT %)',
    '0% (معفى)': '0% (Exempt)',
    '5% (خليجي قياسي)': '5% (GCC Standard)',
    '14% (قيمة مضافة)': '14% (VAT)',
    '15% (سعودي)': '15% (Saudi Arabia)',
    'تاريخ الإصدار': 'Issue Date',
    'تاريخ الاستحقاق': 'Due Date',
    'نقدي (Cash)': 'Cash',
    'آجل 15 يوم (Net 15)': 'Net 15',
    'آجل 30 يوم (Net 30)': 'Net 30',
    'آجل 60 يوم (Net 60)': 'Net 60',
    'اختر العميل لمعاينة رصيده الائتماني': 'Select a customer to review their credit balance.',
    'فحص آلي للحد الائتماني': 'Automatic Credit Limit Check',
    'تجاوز الحد الائتماني باعتماد الإدارة (Admin Credit Override)': 'Administrative Credit Limit Override',
    'بنود الفاتورة وفئات التسعير (Multi-Tier Pricing)': 'Invoice Lines and Pricing Tiers',
    '+ إضافة بند': '+ Add Line',
    'الصنف والرصيد المتاح': 'Product and Available Stock',
    'فئة السعر': 'Price Tier',
    'خصم %': 'Discount %',
    'الضريبة %': 'Tax %',
    'الربح / الهامش': 'Profit / Margin',
    'قيد يومية متزن (Double-Entry Voucher)': 'Balanced Journal Voucher',
    'رقم القيد / المرجع *': 'Entry Number / Reference *',
    '+ إضافة طرف': '+ Add Line',
    'التاريخ:': 'Date:',
    'النوع:': 'Type:',
    'الحالة:': 'Status:',
    'المسجل:': 'Created By:',
    'البيان:': 'Description:',
    'اسم الحساب': 'Account Name',
    'مدين ودائن': 'Debit and Credit',
    'مدين (Debit)': 'Debit',
    'دائن (Credit)': 'Credit',
    'البيان': 'Description',
    'العميل:': 'Customer:',
    'الحد الائتماني:': 'Credit Limit:',
    'نقداً بالخزينة (Cash)': 'Cash',
    'تحويل بنكي CIB (Bank)': 'Bank Transfer',
    'كود الحساب *': 'Account Code *',
    'أصول (Asset)': 'Asset',
    'التزامات (Liability)': 'Liability',
    'استخدم Ctrl أو Cmd لاختيار أكثر من فرع. عدم اختيار أي فرع يمنع المستخدم من الوصول إلى بيانات الفروع.': 'Use Ctrl or Cmd to select multiple branches. No branch selection denies branch-scoped access.',
    'الحد الائتماني (ج.م)': 'Credit Limit (KWD)',
    'ربط المستودع بفرع مطلوب للمستخدمين غير الإداريين، ولتنفيذ حركات مخزون فرعية.': 'A branch assignment is required for non-admin users and branch-scoped stock movements.',
    'الالتزامات (Liabilities)': 'Liabilities',
    'المشتريات والتكاليف': 'Purchases and Costs',
    'يجب أن يحتوي JSON على مصفوفة كائنات أو كائن يحوي مصفوفة rows.': 'JSON must contain an array of objects or an object with a rows array.',
    'تكلفة البضاعة المباعة': 'Cost of Goods Sold',
    'خطأ أثناء تحويل المستند.': 'An error occurred while converting the document.',
    'قراءة فقط': 'Read Only',
    'حجم CSV يتجاوز الحد الأقصى 10 ميغابايت.': 'The CSV file exceeds the 10 MB limit.',
    'مصروف تشغيلي': 'Operating Expense',
    'اختر ملف CSV أولاً.': 'Choose a CSV file first.',
    'تعذر معاينة الملف.': 'Could not preview the file.',
    'مسودة': 'Draft',
    'مسددة جزئياً': 'Partially Paid',
    'بانتظار المعاينة': 'Preview Pending',
    'إجمالي الأصول': 'Total Assets',
    'سجل_التدقيق': 'Audit_Log',
    'إيراد': 'Revenue',
    'فاتورة مبيعات رسمية': 'Posted Sales Invoice',
    'متوقع': 'Forecast',
    'المعرّف': 'ID',
    'حقوق الملكية': 'Equity',
    'المبلغ': 'Amount',
    'الأصول': 'Assets',
    'رقماً': 'a number',
    'الميزانية_العمومية': 'Balance_Sheet',
    'إجمالي الالتزامات وحقوق الملكية': 'Total Liabilities and Equity',
    'دفتر_اليومية': 'Journal_Ledger',
    'تغيّرت إعدادات الاستيراد؛ أعد المعاينة قبل البدء.': 'Import settings changed. Preview the file again before importing.',
    'مرتجعة / ملغاة': 'Returned / Voided',
    'توقف الاستيراد بسبب خطأ.': 'The import stopped because of an error.',
    'فاتورة مبيعات': 'Sales Invoice',
    'صافي الدخل': 'Net Income',
    'الالتزامات': 'Liabilities',
    'قائمة_الدخل': 'Income_Statement',
    'صادرة ومعتمدة': 'Issued',
    'مدفوعة بالكامل': 'Paid',
    'Without branch': 'Without branch',
    'بدون فرع': 'No Branch',
    'يجب أن تكون': 'must be',
    'جارٍ تحميل': 'Loading',
    'تعذر تحميل': 'Could not load',
    'تعذر حفظ': 'Could not save',
    'تعذر استيراد': 'Could not import',
    'تم تحميل': 'Loaded',
    'تم حفظ': 'Saved',
    'تم إنشاء': 'Created',
    'لا توجد': 'No',
    'لا يوجد': 'No',
    'حساب': 'account',
    'الفرع': 'branch',
    'المستودع': 'warehouse',
    'الصنف': 'product',
    'الحساب': 'account',
    'الفاتورة': 'invoice',
    'الموظف': 'employee',
    'الكمية': 'quantity',
    'المستخدم': 'user',
    'السعر': 'price',
    'المبلغ': 'amount',
    'البيان': 'description',
    'دفتر القيود اليومية (General Ledger)': 'Journal Ledger',
    'القيود اليومية المزدوجة المتزنة المرحلة آلياً ويدوياً، مع سندات القبض والصرف وعكس القيود': 'Balanced, posted journals with receipts, payments, and reversals',
    'قيد يومية متزن جديد': 'New Balanced Journal Entry',
    'رقم القيد': 'Entry Number',
    'البيان / الوصف': 'Description',
    'نوع الحركة': 'Transaction Type',
    'المبلغ الإجمالي': 'Total Amount',
    'إدارة العملاء والحدود الائتمانية': 'Customers and Credit Management',
    'تحديد فئات العملاء (VIP / جملة / تجزئة) وضبط الحدود الائتمانية ومتابعة الأرصدة المفتوحة': 'Manage customer tiers, credit limits, and open balances',
    'الموقف الائتماني': 'Credit Status',
    'كتالوج المنتجات والمخزون': 'Product Catalog and Inventory',
    'تتبع مستويات المخزون المتاح، أسعار البيع والتكلفة، ونقاط إعادة الطلب': 'Track available stock, prices, costs, and reorder points',
    'حالة المخزون': 'Stock Status',
    'المستودعات ونقاط التخزين': 'Warehouses and Storage Locations',
    'إدارة المخازن الرئيسية والفرعية ومواقع الصرف والتوريد': 'Manage primary and branch warehouses and stock locations',
    'حركات المخزون': 'Stock Movements',
    'إدخال وصرف وتحويل آمن بين المستودعات. تُرفض الحركات التي تتجاوز الرصيد المتاح.': 'Receive, issue, and transfer stock. Movements exceeding available stock are rejected.',
    'نوع الحركة *': 'Movement Type *',
    'إدخال مخزون': 'Stock In',
    'صرف مخزون': 'Stock Out',
    'تحويل بين مستودعين': 'Warehouse Transfer',
    'الصنف *': 'Product *',
    'جارٍ تحميل الأصناف...': 'Loading products…',
    'مستودع المصدر *': 'Source Warehouse *',
    'مستودع الوجهة *': 'Destination Warehouse *',
    'الكمية (عدد صحيح) *': 'Quantity (whole number) *',
    'رقم المرجع': 'Reference',
    'سبب الحركة / ملاحظة': 'Reason / Notes',
    'آخر 100 حركة بحسب الفرع المحدد': 'Latest 100 movements for the selected branch',
    'رقم الحركة': 'Movement ID',
    'المصدر': 'Source',
    'الوجهة': 'Destination',
    'أسعار متعددة لكل صنف حسب الدرجة والعميل والفرع. التعديل والإضافة والحذف لمدير النظام فقط.': 'Product prices can vary by tier, customer, and branch. Only administrators can edit pricing.',
    'تحديث الأسعار': 'Refresh Prices',
    'عرض الأسعار حسب الفرع': 'Filter Prices by Branch',
    'كل النطاقات المصرح بها': 'All Authorized Branches',
    'اختر الصنف': 'Select Product',
    'درجة السعر *': 'Price Tier *',
    'تجزئة (Retail)': 'Retail',
    'جملة (Wholesale)': 'Wholesale',
    'خاص (Special)': 'Special',
    'مخصص (Custom)': 'Custom',
    'سعر عام': 'Global Price',
    'جميع الفروع المصرح بها': 'All Authorized Branches',
    'العملة *': 'Currency *',
    'سعر الوحدة *': 'Unit Price *',
    'سعر نشط': 'Active Price',
    'إضافة السعر': 'Add Price',
    'سعر الوحدة': 'Unit Price',
    'الأشهر التاريخية (1–36)': 'Historical Months (1–36)',
    'أشهر التوقع (1–12)': 'Forecast Months (1–12)',
    'حساب التوقعات': 'Generate Forecast',
    'طريقة التوقع:': 'Forecast Method:',
    'الشهر': 'Month',
    'الإيرادات': 'Revenue',
    'المصروفات': 'Expenses',
    'صافي الربح': 'Net Profit',
    'اختر الفترة ثم احسب التوقعات.': 'Choose a period and generate the forecast.',
    'عرض بيانات الموردين وأوامر الشراء حسب الفرع النشط.': 'View suppliers and purchase orders for the active branch.',
    'الموردون': 'Suppliers',
    'المورد': 'Supplier',
    'جهة الاتصال': 'Contact',
    'أوامر الشراء': 'Purchase Orders',
    'رقم الأمر': 'Order Number',
    'بيانات الموظفين ومسيرات الرواتب المتاحة للدور والفرع الحالي.': 'Employee and payroll records available for the current role and branch.',
    'الموظفون': 'Employees',
    'الاسم': 'Name',
    'المسمى': 'Job Title',
    'القسم': 'Department',
    'الرواتب': 'Payroll',
    'الموظف': 'Employee',
    'تاريخ الصرف': 'Payment Date',
    'الصافي': 'Net Amount',
    'استيراد دفعات CSV أو JSON للمنتجات والأسعار وحركات المخزون والفواتير مع اكتشاف الفاصل والتحقق من الصفوف وتقرير أخطاء.': 'Import products, prices, stock movements, and invoices from CSV or JSON with delimiter detection and row-level validation.',
    'الكيان': 'Entity',
    'تطبيق أثر المخزون': 'Apply Stock Effects',
    'رقم الصف': 'Row',
    'النتيجة': 'Result',
    'التفاصيل': 'Details',
    'لا توجد معاينة بعد.': 'No preview yet.',
    'توزيع الإيرادات والمصروفات على الفروع والإدارات لقياس ربحية كل وحدة': 'Allocate revenue and expenses by branch or department.',
    'إضافة مركز تكلفة': 'Add Cost Center',
    'كود المركز': 'Center Code',
    'اسم مركز التكلفة': 'Cost Center Name',
    'سجل الرقابة والتدقيق (Audit Trail)': 'Audit Trail',
    'توثيق كافة العمليات الحساسة (إنشاء، تعديل، حذف، اعتماد، عكس، وسداد) بالوقت والمنفذ': 'Track sensitive actions, including create, edit, delete, approve, reverse, and payment.',
    'جميع الإجراءات': 'All Actions',
    'جميع الكيانات': 'All Entities',
    'نوع الإجراء': 'Action',
    'الكيان المتأثر': 'Affected Entity',
    'الوقت والتاريخ': 'Timestamp',
    'المنفذ': 'Performed By',
    'التفاصيل الكاملة': 'Full Details',
    'إعدادات المنشأة والهوية الضريبية': 'Company and Tax Settings',
    'تُستخدم هذه البيانات في ترويسة الفواتير الضريبية والتقارير المالية المطبوعة': 'These details appear on tax invoices and printed financial reports.',
    'اسم المنشأة / الشركة *': 'Company Name *',
    'رمز العملة *': 'Currency Code *',
    'الرقم الضريبي (Tax/VAT ID)': 'Tax/VAT ID',
    'السجل التجاري': 'Commercial Registration',
    'رابط شعار الشركة (Logo URL)': 'Company Logo URL',
    'إدارة المستخدمين والصلاحيات — New Trina Company': 'Users and Permissions — New Trina Company',
    'إنشاء وتعديل حسابات الموظفين وتحديد الأدوار (Admin, Accountant, Sales, Warehouse, User)': 'Create user accounts and assign roles and branch access.',
    'المستخدمون والفروع': 'Users and Branches',
    'تغييرات الصلاحيات تطبق من الخادم، وتظل قيود الفروع والتحقق الخاص بالعمليات مفعلة.': 'Permission changes are enforced by the server; branch and workflow checks remain active.',
    'ملاحظات وشروط الفاتورة': 'Invoice Notes and Terms',
    'المجموع الفرعي:': 'Subtotal:',
    'خصم إضافي للفاتورة (%):': 'Additional Invoice Discount (%):',
    'إجمالي الخصومات:': 'Total Discounts:',
    'ضريبة القيمة المضافة (VAT):': 'Value Added Tax (VAT):',
    'الإجمالي الكلي:': 'Grand Total:',
    'المعادل بالعملة الأساسية (KWD):': 'Base Currency Equivalent (KWD):',
    'صافي ربح الفاتورة (تقديري):': 'Estimated Invoice Profit:',
    'المسدد الآن:': 'Paid Now:',
    'الرصيد المتبقي:': 'Remaining Balance:',
    'ترحيل وإصدار المستند': 'Post and Issue Document',
    'تاريخ القيد *': 'Entry Date *',
    'قيد تسوية عامة (General)': 'General Journal',
    'مصروفات (Expense)': 'Expense',
    'إيرادات (Income)': 'Income',
    'البيان العام *': 'Entry Description *',
    'أطراف القيد المحاسبي (Debit / Credit)': 'Journal Lines (Debit / Credit)',
    'الحساب الفرعي *': 'Posting Account *',
    'مدين (Debit)': 'Debit',
    'دائن (Credit)': 'Credit',
    'شرح البند': 'Line Description',
    'إجمالي المدين:': 'Total Debit:',
    'إجمالي الدائن:': 'Total Credit:',
    'الفرق:': 'Difference:',
    'ترحيل القيد المالي': 'Post Journal Entry',
    'تفاصيل القيد المحاسبي': 'Journal Entry Details',
    'عكس هذا القيد (Reverse)': 'Reverse Journal Entry',
    'كشف الرصيد والحد الائتماني': 'Credit Limit and Balance',
    'الرصيد المفتوح الحالي:': 'Current Open Balance:',
    'الرصيد المتاح:': 'Available Credit:',
    'فواتير غير مسددة:': 'Unpaid Invoices:',
    'نسبة استهلاك الائتمان:': 'Credit Utilization:',
    'سداد دفعة للفاتورة': 'Record Invoice Payment',
    'الرصيد المتبقي على الفاتورة:': 'Invoice Balance:',
    'مبلغ السداد المطلوب *': 'Payment Amount *',
    'طريقة السداد': 'Payment Method',
    'ملاحظات السند': 'Voucher Notes',
    'تأكيد السداد والترحيل': 'Confirm and Post Payment',
    'إضافة حساب بدليل الحسابات': 'Add Chart of Accounts Entry',
    'نوع الحساب *': 'Account Type *',
    'اسم الحساب (عربي) *': 'Account Name *',
    'اسم الحساب (إنجليزي)': 'English Account Name',
    'الطبيعة المالية': 'Normal Balance',
    'الحساب الرئيسي (الأصل)': 'Parent Account',
    'حساب يقبل القيود (فرعي)': 'Allow Posting (Detail Account)',
    'نشط': 'Active',
    'غير نشط': 'Inactive',
    'معطل': 'Disabled',
    'متوفر': 'In stock',
    'منخفض': 'Low',
    'تعديل': 'Edit',
    'حذف': 'Delete',
    'السابق': 'Previous',
    'التالي': 'Next',
    'تجميعي': 'Group',
    'يقبل القيود': 'Posting enabled',
    'طبيعة مدينة': 'Debit balance',
    'طبيعة دائنة': 'Credit balance',
    '+ فرعي': '+ Child',
    'إضافة حساب فرعي': 'Add child account',
    'حفظ الحساب': 'Save Account',
    'إضافة منتج جديد': 'Add New Product',
    'كود الصنف (SKU) *': 'SKU *',
    'اسم المنتج *': 'Product Name *',
    'سعر التجزئة (Retail) *': 'Retail Price *',
    'سعر الجملة (Wholesale)': 'Wholesale Price',
    'السعر الخاص (Special)': 'Special Price',
    'أقل سعر مسموح (Min)': 'Minimum Allowed Price',
    'سعر التكلفة (Cost) *': 'Cost Price *',
    'رصيد المخزون': 'Stock on Hand',
    'نقطة إعادة الطلب': 'Reorder Point',
    'السماح بتعديل السعر يدوياً (Custom Price)': 'Allow Manual Price Override',
    'إضافة مستخدم جديد': 'Add New User',
    'اسم المستخدم (Username) *': 'Username *',
    'الاسم الكامل *': 'Full Name *',
    'البريد الإلكتروني (للدخول بالبريد)': 'Email Address',
    'حساب نشط': 'Active Account',
    'الفروع المسموحة للمستخدم': 'User Branch Access',
    'كلمة المرور': 'Password',
    '(8 أحرف فأكثر)': '(8 characters minimum)',
    'إضافة عميل جديد': 'Add New Customer',
    'اسم العميل *': 'Customer Name *',
    'تصنيف العميل': 'Customer Tier',
    'عميل مميز (VIP)': 'VIP Customer',
    'الرقم الضريبي': 'Tax ID',
    'إضافة مستودع جديد': 'Add New Warehouse',
    'اسم المستودع *': 'Warehouse Name *',
    'الفرع التابع له المستودع *': 'Assigned Branch *',
    'كود مركز التكلفة *': 'Cost Center Code *',
    'اسم مركز التكلفة *': 'Cost Center Name *',
    'حفظ المركز': 'Save Cost Center'
}));

function translateEnglishText(value) {
    const text = String(value ?? '');
    const exact = ENGLISH_UI_TEXT.get(text.trim());
    if (exact) return text.replace(text.trim(), exact);
    let translated = text;
    for (const [source, target] of [...ENGLISH_UI_TEXT.entries()].sort((a, b) => b[0].length - a[0].length)) {
        if (translated.includes(source)) translated = translated.replaceAll(source, target);
    }
    return translated;
}

function localizeEnglishUi(root = document) {
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    let node;
    while ((node = walker.nextNode())) {
        if (node.nodeValue && /[\u0600-\u06ff]/.test(node.nodeValue)) {
            const translated = translateEnglishText(node.nodeValue);
            if (translated !== node.nodeValue) node.nodeValue = translated;
        }
    }
    root.querySelectorAll?.('[placeholder], [title], [aria-label], [data-keywords]').forEach(element => {
        for (const attribute of ['placeholder', 'title', 'aria-label', 'data-keywords']) {
            if (element.hasAttribute(attribute)) element.setAttribute(attribute, translateEnglishText(element.getAttribute(attribute)));
        }
    });
}

let currentUserRole = 'User';
let currentUser = null;
let currentTenant = null;
let sessionToken = null;
let currentBranchId = Number(localStorage.getItem(BRANCH_STORAGE_KEY) || 0) || null;
let globalBranches = [];
let currentSection = 'dashboard';

function readStoredSession() {
    try {
        const raw = localStorage.getItem(SESSION_STORAGE_KEY);
        if (!raw) return null;
        const session = JSON.parse(raw);
        if (!session || !session.token || !session.user) return null;
        if (session.expiresAt && new Date(session.expiresAt).getTime() <= Date.now()) {
            localStorage.removeItem(SESSION_STORAGE_KEY);
            return null;
        }
        return session;
    } catch {
        return null;
    }
}

function getCurrentUserDisplayName() {
    const fullName = currentUser?.fullName || currentUser?.username || 'User';
    return /[\u0600-\u06FF]/.test(fullName)
        ? (currentUser?.username || 'User')
        : translateEnglishText(fullName);
}

function getCompanyDisplayName(value) {
    const englishName = String(value || '').split(/[|•]/).map(part => part.trim()).find(part => /[A-Za-z]/.test(part));
    return englishName || currentTenant?.name || 'Workspace';
}

function applyTenantBranding() {
    const companyName = currentTenant?.name || getCompanyDisplayName(globalSettings.companyName);
    const company = document.getElementById('topbarCompanyName');
    const planLabel = document.getElementById('topbarTenantPlan');
    const planName = document.getElementById('tenantPlanName');
    const greeting = document.getElementById('dashboardGreeting');
    const userName = getCurrentUserDisplayName();
    if (company) company.textContent = companyName;
    if (planLabel) planLabel.textContent = `${currentTenant?.plan?.name || currentTenant?.plan || 'Workspace'} · ${currentTenant?.currencyCode || 'KWD'}`;
    if (planName) planName.textContent = currentTenant?.plan?.name || currentTenant?.plan || 'Free Trial';
    if (greeting) greeting.innerHTML = `<i class="fa-solid fa-gauge-high text-blue-600"></i> Welcome back, ${escapeHtml(userName)}!`;
    if (currentTenant?.currencyCode) {
        const currencySymbols = { KWD: 'د.ك', SAR: 'ر.س', EGP: 'ج.م', USD: 'USD', EUR: 'EUR' };
        globalSettings.currencySymbol = currencySymbols[currentTenant.currencyCode] || currentTenant.currencyCode;
    }
}

function applySession(session) {
    sessionToken = session.token;
    currentUser = session.user;
    currentTenant = session.tenant || currentTenant;
    currentUserRole = session.role || session.user?.role || 'User';
    localStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(session));
    // Remove the legacy spoofable role store; role now comes from the signed token only.
    localStorage.removeItem('ERP_USER_ROLE');

    const overlay = document.getElementById('loginScreenOverlay');
    const shell = document.getElementById('erpAppShell');
    if (overlay) overlay.classList.add('hidden');
    if (shell) shell.classList.remove('hidden');

    const fullNameEl = document.getElementById('topbarUserFullName');
    const roleEl = document.getElementById('topbarUserRole');
    const badge = document.getElementById('activeRoleBadge');
    if (fullNameEl) fullNameEl.textContent = getCurrentUserDisplayName();
    if (roleEl) roleEl.textContent = currentUserRole;
    if (badge) badge.textContent = ROLE_TITLES[currentUserRole] || currentUserRole;

    applyTenantBranding();
    applyRolePermissions(currentUserRole);
}

function clearSession(showLogin = true, message = '') {
    sessionToken = null;
    currentUser = null;
    currentTenant = null;
    currentUserRole = 'User';
    localStorage.removeItem(SESSION_STORAGE_KEY);
    localStorage.removeItem('ERP_USER_ROLE');

    if (showLogin) {
        showLoginScreen(message || 'Sign in to continue.');
    }
}

function showLoginScreen(message = '') {
    const overlay = document.getElementById('loginScreenOverlay');
    const shell = document.getElementById('erpAppShell');
    if (overlay) overlay.classList.remove('hidden');
    if (shell) shell.classList.add('hidden');
    const errorBox = document.getElementById('loginErrorBox');
    const errorText = document.getElementById('loginErrorText');
    if (message && errorBox && errorText) {
        errorText.textContent = message;
        errorBox.classList.remove('hidden');
        errorBox.classList.add('flex');
    } else if (errorBox) {
        errorBox.classList.add('hidden');
        errorBox.classList.remove('flex');
    }
    const password = document.getElementById('loginPassword');
    if (password) password.value = '';
    applyTenantBranding();
}

function applyRolePermissions(role) {
    document.querySelectorAll('[data-role-allowed]').forEach(el => {
        el.classList.toggle('hidden', !isRoleAllowedForElement(el, role));
    });
    document.querySelectorAll('[data-permission-module][data-permission-action]').forEach(el => {
        el.classList.toggle('hidden', !isRoleAllowedForElement(el, role));
    });

    const canViewMargins = role === 'Admin' || role === 'Accountant';
    document.querySelectorAll('[data-margin-only]').forEach(el => {
        el.style.display = canViewMargins ? '' : 'none';
    });
    const isPlatformAdmin = role === 'PlatformSuperAdmin';
    document.querySelectorAll('[data-permission-module]').forEach(el => {
        el.classList.toggle('hidden', isPlatformAdmin);
    });
    document.getElementById('tenantPlanCard')?.classList.toggle('hidden', isPlatformAdmin);
    document.getElementById('btnModulesHub')?.classList.toggle('hidden', isPlatformAdmin);
    document.getElementById('globalBranchContext')?.classList.toggle('hidden', isPlatformAdmin);
    document.querySelectorAll('#erpWorkspace main > section').forEach(section => {
        if (section.id !== 'section-platform-tenants') section.classList.toggle('hidden', isPlatformAdmin);
    });
}

// Kept for backwards compatibility with older markup. The backend role is never changed here.
function setAppRole(role) {
    currentUserRole = role || currentUserRole;
    applyRolePermissions(currentUserRole);
    const badge = document.getElementById('activeRoleBadge');
    if (badge) badge.innerText = ROLE_TITLES[currentUserRole] || currentUserRole;
}

// Global API Fetch wrapper: injects the signed Bearer token + active branch, never a client-selected role.
async function apiFetch(url, options = {}) {
    const fetchOptions = { ...options };
    const includeBranchContext = fetchOptions.includeBranchContext !== false;
    delete fetchOptions.includeBranchContext;
    const headers = new Headers(fetchOptions.headers || {});
    if (sessionToken) {
        headers.set('Authorization', `Bearer ${sessionToken}`);
    }
    if (includeBranchContext && currentBranchId) {
        headers.set('X-Branch-ID', String(currentBranchId));
    }
    fetchOptions.headers = headers;

    const response = await fetch(url, fetchOptions);
    if (response.status === 401 && !String(url).toLowerCase().includes('/auth/login')) {
        clearSession(true, 'Your session expired or was revoked. Please sign in again.');
    }
    if (response.status === 403) {
        const error = await response.clone().json().catch(() => ({}));
        showToast(error.message || 'You are not allowed to perform this action or access this branch.', 'error');
    }
    return response;
}

// ============================================================================
// LOGIN / LOGOUT / SESSION RESTORE
// ============================================================================
async function handleLoginSubmit(event) {
    if (event && typeof event.preventDefault === 'function') event.preventDefault();

    const usernameInput = document.getElementById('loginUsername');
    const passwordInput = document.getElementById('loginPassword');
    const errorBox = document.getElementById('loginErrorBox');
    const errorText = document.getElementById('loginErrorText');
    const submitButton = document.getElementById('btnLoginSubmit');

    const username = (usernameInput?.value || '').trim();
    const password = passwordInput?.value || '';

    if (errorBox) {
        errorBox.classList.add('hidden');
        errorBox.classList.remove('flex');
    }

    if (!username || !password) {
        if (errorBox && errorText) {
            errorText.textContent = 'Enter your username (or email address) and password.';
            errorBox.classList.remove('hidden');
            errorBox.classList.add('flex');
        }
        return;
    }

    const originalButtonHtml = submitButton ? submitButton.innerHTML : '';
    const quickLoginButtons = Array.from(document.querySelectorAll('button[onclick^="quickLogin("]'));
    const quickButtonDisabledStates = quickLoginButtons.map(button => button.disabled);
    if (submitButton) {
        submitButton.disabled = true;
        submitButton.innerHTML = '<i class="fa-solid fa-spinner fa-spin"></i><span>Signing in...</span>';
    }
    quickLoginButtons.forEach(button => { button.disabled = true; });

    try {
        const response = await fetch(`${API_URL}/Auth/login`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                username,
                password,
                tenantSlug: document.getElementById('loginTenantSlug')?.value.trim() || null
            })
        });

        const data = await response.json().catch(() => ({}));
        if (!response.ok || !data.token) {
            throw new Error(translateEnglishText(data.message) || 'Invalid username or password, or the server could not be reached.');
        }

        applySession({
            token: data.token,
            expiresAt: data.expiresAt,
            role: data.role || data.user?.role || 'User',
            tenant: data.tenant || null,
            user: data.user || { username, fullName: username, role: data.role || 'User' }
        });

        if (passwordInput) passwordInput.value = '';
        if (currentUserRole === 'PlatformSuperAdmin') {
            switchSection('platform-tenants');
            showToast('Signed in to the SaaS platform console.', 'success');
            return;
        }
        await loadTenantProfile();
        showToast(`Welcome, ${getCurrentUserDisplayName()}`, 'success');
        await loadBranches();
        if (!sessionToken) return;
        await loadFrontendRolePermissions();
        applyRolePermissions(currentUserRole);
        switchSection('dashboard');
    } catch (error) {
        if (errorBox && errorText) {
            errorText.textContent = error.message || 'Could not sign in. Check your credentials and try again.';
            errorBox.classList.remove('hidden');
            errorBox.classList.add('flex');
        }
        clearSession(false);
    } finally {
        if (submitButton) {
            submitButton.disabled = false;
            submitButton.innerHTML = originalButtonHtml;
        }
        quickLoginButtons.forEach((button, index) => {
            button.disabled = quickButtonDisabledStates[index];
        });
    }
}

function fillDemoLogin(username, password) {
    const usernameInput = document.getElementById('loginUsername');
    const passwordInput = document.getElementById('loginPassword');
    if (usernameInput) usernameInput.value = username;
    if (passwordInput) passwordInput.value = password;
    const errorBox = document.getElementById('loginErrorBox');
    if (errorBox) errorBox.classList.add('hidden');
}

async function quickLogin(username, password, tenantSlug = '') {
    fillDemoLogin(username, password);
    const tenantInput = document.getElementById('loginTenantSlug');
    if (tenantInput) tenantInput.value = tenantSlug;
    await handleLoginSubmit(null);
}

function toggleTenantSignup(show) {
    document.getElementById('tenantSignupForm')?.classList.toggle('hidden', !show);
    if (show) document.getElementById('signupCompanyName')?.focus();
}

async function registerTenant(event) {
    event.preventDefault();
    const button = document.getElementById('btnTenantSignup');
    if (button) button.disabled = true;
    try {
        const response = await fetch(`${API_URL}/saas/register-tenant`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                companyName: document.getElementById('signupCompanyName').value.trim(),
                workspaceSlug: document.getElementById('signupWorkspaceSlug').value.trim() || null,
                fullName: document.getElementById('signupFullName').value.trim(),
                email: document.getElementById('signupEmail').value.trim(),
                password: document.getElementById('signupPassword').value,
                currencyCode: document.getElementById('signupCurrency').value
            })
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, `Workspace signup failed (HTTP ${response.status}).`));
        const result = await response.json().catch(() => ({}));
        document.getElementById('loginUsername').value = document.getElementById('signupEmail').value.trim();
        document.getElementById('loginPassword').value = document.getElementById('signupPassword').value;
        document.getElementById('loginTenantSlug').value = result.slug || '';
        document.getElementById('signupPassword').value = '';
        toggleTenantSignup(false);
        showToast('Workspace created. Signing you in…', 'success');
        await handleLoginSubmit(null);
    } catch (error) {
        const errorBox = document.getElementById('loginErrorBox');
        const errorText = document.getElementById('loginErrorText');
        if (errorText) errorText.textContent = error.message || 'Workspace signup failed.';
        errorBox?.classList.remove('hidden');
        errorBox?.classList.add('flex');
    } finally {
        if (button) button.disabled = false;
    }
}

async function loadTenantProfile() {
    const response = await apiFetch(`${API_URL}/saas/me`, { includeBranchContext: false });
    if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not load workspace details.'));
    currentTenant = await response.json();
    applyTenantBranding();
    const usage = currentTenant.usage || {};
    const plan = currentTenant.plan || {};
    const usageText = document.getElementById('tenantUsageText');
    const quota = value => value === null || value === undefined || Number(value) >= 2147483647 ? 'Unlimited' : Number(value).toLocaleString('en-US');
    if (usageText) usageText.textContent =
        `${usage.users || 0}/${quota(plan.maxUsers)} users · ${usage.branches || 0}/${quota(plan.maxBranches)} branches · ${usage.warehouses || 0}/${quota(plan.maxWarehouses)} warehouses`;
    localStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify({
        ...readStoredSession(),
        tenant: {
            id: currentTenant.tenantId,
            name: currentTenant.name,
            slug: currentTenant.slug,
            currencyCode: currentTenant.currencyCode,
            status: currentTenant.status,
            plan: currentTenant.plan
        }
    }));
}

async function openSaasBilling() {
    const modal = document.getElementById('saasBillingModal');
    const status = document.getElementById('saasBillingStatus');
    const options = document.getElementById('saasPlanOptions');
    modal?.classList.remove('hidden');
    modal?.classList.add('flex');
    if (status) status.textContent = 'Loading available plans…';
    if (options) options.innerHTML = '';
    try {
        const response = await apiFetch(`${API_URL}/saas/plans`, { includeBranchContext: false });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Unable to load subscription plans.'));
        const plans = await response.json();
        if (!plans.length) throw new Error('No active plans are available.');
        const quota = value => Number(value) >= 2147483647 ? 'Unlimited' : Number(value).toLocaleString('en-US');
        options.innerHTML = plans.map(plan => `<button type="button" data-plan-code="${escapeHtml(plan.code)}" class="saas-plan-option rounded-xl border border-slate-700 bg-slate-900 p-4 text-left hover:border-sky-500">
            <span class="block text-sm font-extrabold">${escapeHtml(plan.name)}</span>
            <span class="mt-1 block text-xs text-slate-400">${quota(plan.maxUsers)} users · ${quota(plan.maxBranches)} branches · ${quota(plan.maxWarehouses)} warehouses</span>
        </button>`).join('');
        options.querySelectorAll('.saas-plan-option').forEach(button => {
            button.addEventListener('click', () => changeSaasPlan(button.dataset.planCode));
        });
        if (status) status.textContent = 'Plan changes update workspace limits. Checkout and payment processing are not configured.';
    } catch (error) {
        if (status) status.textContent = error.message;
    }
}

function closeSaasBilling() {
    const modal = document.getElementById('saasBillingModal');
    modal?.classList.add('hidden');
    modal?.classList.remove('flex');
}

async function changeSaasPlan(planCode) {
    const status = document.getElementById('saasBillingStatus');
    try {
        const response = await apiFetch(`${API_URL}/saas/subscription`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            includeBranchContext: false,
            body: JSON.stringify({ planCode })
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not change plan.'));
        const result = await response.json();
        await loadTenantProfile();
        if (status) status.textContent = result.message || 'Plan updated.';
        showToast(result.message || 'Plan updated.', 'success');
    } catch (error) {
        if (status) status.textContent = error.message;
        showToast(error.message || 'Could not change plan.', 'error');
    }
}

function toggleSaasTheme() {
    const isLight = document.body.classList.toggle('saas-light');
    localStorage.setItem('ERP_SAAS_THEME', isLight ? 'light' : 'dark');
    const icon = document.getElementById('themeToggleIcon');
    if (icon) icon.className = `fa-solid ${isLight ? 'fa-moon' : 'fa-sun'}`;
}

async function loadPlatformTenants() {
    const body = document.getElementById('platformTenantsTableBody');
    const status = document.getElementById('platformTenantsStatus');
    if (!body) return;
    if (status) status.textContent = 'Loading tenant workspaces…';
    try {
        const response = await apiFetch(`${API_URL}/saas/platform/tenants`, { includeBranchContext: false });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not load tenant workspaces.'));
        const data = await response.json();
        const tenants = Array.isArray(data) ? data : data.value || [];
        body.innerHTML = tenants.map(tenant => {
            const isPlatformTenant = Number(tenant.tenantId) === 2;
            const action = tenant.status === 'Suspended' ? 'Active' : 'Suspended';
            const actionLabel = action === 'Active' ? 'Reactivate' : 'Suspend';
            return `<tr class="border-b border-slate-700">
                <td class="p-3 font-bold">${escapeHtml(tenant.name)}</td>
                <td class="p-3 font-mono">${escapeHtml(tenant.slug)}</td>
                <td class="p-3">${escapeHtml(tenant.plan || '—')}</td>
                <td class="p-3">${escapeHtml(tenant.currencyCode)}</td>
                <td class="p-3">${escapeHtml(tenant.status)}</td>
                <td class="p-3">${Number(tenant.users) || 0}</td>
                <td class="p-3">${tenant.createdAt ? new Date(tenant.createdAt).toLocaleDateString('en-US') : '—'}</td>
                <td class="p-3"><button type="button" class="platform-tenant-status rounded-lg border border-slate-600 px-2.5 py-1.5 text-xs font-bold hover:border-sky-500" data-tenant-id="${Number(tenant.tenantId)}" data-tenant-status="${action}" ${isPlatformTenant ? 'disabled title="The platform workspace cannot be suspended."' : ''}>${actionLabel}</button></td>
            </tr>`;
        }).join('') || '<tr><td colspan="8" class="p-6 text-center text-slate-500">No workspaces found.</td></tr>';
        body.querySelectorAll('.platform-tenant-status:not(:disabled)').forEach(button => {
            button.addEventListener('click', () => updatePlatformTenantStatus(
                Number(button.dataset.tenantId),
                button.dataset.tenantStatus
            ));
        });
        if (status) status.textContent = `${tenants.length} workspaces`;
    } catch (error) {
        if (status) status.textContent = error.message || 'Could not load tenant workspaces.';
        showToast(error.message || 'Could not load tenant workspaces.', 'error');
    }
}

async function updatePlatformTenantStatus(tenantId, status) {
    if (!Number.isInteger(tenantId) || tenantId <= 0 || !['Active', 'Suspended'].includes(status)) return;
    try {
        const response = await apiFetch(`${API_URL}/saas/platform/tenants/${tenantId}/status`, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            includeBranchContext: false,
            body: JSON.stringify({ status })
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not update tenant status.'));
        showToast(`Workspace status changed to ${status}.`, 'success');
        await loadPlatformTenants();
    } catch (error) {
        showToast(error.message || 'Could not update tenant status.', 'error');
    }
}

async function initializeDevDemoLogins() {
    try {
        const response = await fetch(`${API_URL.replace(/\/api$/, '')}/health`);
        const health = response.ok ? await response.json() : null;
        document.getElementById('devDemoLogin')?.classList.toggle('hidden', health?.environment !== 'Development');
    } catch {
        document.getElementById('devDemoLogin')?.classList.add('hidden');
    }
}

function logoutUser() {
    clearSession(false);
    showLoginScreen('You have been signed out successfully.');
    const usernameInput = document.getElementById('loginUsername');
    if (usernameInput) usernameInput.value = '';
    showToast('Signed out', 'success');
}

async function restoreSession() {
    const session = readStoredSession();
    if (!session) {
        showLoginScreen();
        return;
    }

    applySession(session);

    try {
        const response = await fetch(`${API_URL}/Auth/me`, {
            headers: { 'Authorization': `Bearer ${session.token}` }
        });
        if (!response.ok) throw new Error('SESSION_INVALID');

        const me = await response.json();
        const user = me.user || session.user;
        applySession({
            token: session.token,
            expiresAt: session.expiresAt,
            role: user.role || session.role,
            tenant: me.tenant || session.tenant || null,
            user
        });

        if (currentUserRole === 'PlatformSuperAdmin') {
            switchSection('platform-tenants');
            return;
        }
        await loadTenantProfile();
        await loadBranches();
        await loadFrontendRolePermissions();
        applyRolePermissions(currentUserRole);
        switchSection('dashboard');
    } catch {
        clearSession(false);
        showLoginScreen('Your session expired. Please sign in again.');
    }
}

// ============================================================================
// BRANCH CONTEXT
// ============================================================================
async function loadBranches() {
    try {
        const response = await apiFetch(`${API_URL}/Branches?isActive=true`);
        if (!response.ok) {
            const data = await response.json().catch(() => ({}));
            throw new Error(data.message || `Could not load branches (HTTP ${response.status}).`);
        }
        globalBranches = await response.json();

        const select = document.getElementById('globalBranchSelect');
        if (!select) return;

        const selected = currentBranchId;
        const allBranchesLabel = currentUserRole === 'Admin' ? 'كل الفروع' : 'كل الفروع المصرح بها';
        select.innerHTML = `<option value="">${allBranchesLabel}</option>` + globalBranches
            .map(b => `<option value="${b.branchID}">${escapeHtml(b.code)} - ${escapeHtml(b.nameEn || b.nameAr)}</option>`)
            .join('');

        const hasSelected = selected && globalBranches.some(b => Number(b.branchID) === Number(selected));
        select.value = hasSelected ? String(selected) : '';
        if (!hasSelected) {
            if (currentUserRole !== 'Admin' && globalBranches.length === 1) {
                currentBranchId = Number(globalBranches[0].branchID);
                localStorage.setItem(BRANCH_STORAGE_KEY, String(currentBranchId));
                select.value = String(currentBranchId);
            } else {
                currentBranchId = null;
                localStorage.removeItem(BRANCH_STORAGE_KEY);
            }
        }
    } catch (error) {
        console.warn('Unable to load branches', error);
        globalBranches = [];
        showToast(error.message || 'Could not load your authorized branches.', 'error');
    }
}

function setActiveBranch(value) {
    const parsed = Number(value);
    currentBranchId = Number.isFinite(parsed) && parsed > 0 ? parsed : null;
    if (currentBranchId) {
        localStorage.setItem(BRANCH_STORAGE_KEY, String(currentBranchId));
    } else {
        localStorage.removeItem(BRANCH_STORAGE_KEY);
    }

    if (currentSection === 'pricing') {
        const pricingFilter = document.getElementById('pricingFilterBranchId');
        if (pricingFilter) {
            pricingFilter.value = currentBranchId ? String(currentBranchId) : '';
            pricingFilterInitialized = true;
        }
    }

    const branch = globalBranches.find(b => Number(b.branchID) === Number(currentBranchId));
    showToast(branch
        ? `Branch filter applied: ${branch.nameEn || branch.nameAr}`
        : currentUserRole === 'Admin' ? 'Showing all branches.' : 'Showing your authorized branches.', 'success');
    refreshCurrentSection();
}

async function refreshCurrentSection() {
    if (currentSection === 'statements') return loadFinancialStatements();
    if (currentSection === 'coa') return loadChartOfAccounts();
    if (currentSection === 'sales') return loadInvoicesTable();
    if (currentSection === 'finance') return loadFinanceData();
    if (currentSection === 'stock') return loadStockModule();
    if (currentSection === 'pricing') return loadPricingMatrix();
    if (currentSection === 'forecast') return loadFinanceForecast();
    if (currentSection === 'costcenters') return loadCostCenters();
    if (currentSection === 'users') return loadUsersTable();
    if (currentSection === 'audit') return loadAuditLogsTable();
    return switchSection(currentSection);
}

// ============================================================================
// RESET API FUNCTIONALITY
// ============================================================================
function resetApiConfig() {
    localStorage.removeItem('ENTERPRISE_API_URL');
    showToast("تم إعادة ضبط إعدادات API وتسجيل الخروج", "error");
    
    // Clear the authenticated session
    localStorage.removeItem(SESSION_STORAGE_KEY);
    localStorage.removeItem('ERP_USER_ROLE');

    // Force re-login by redirecting to login page
    window.location.href = 'index.html?reset-api=true';
}

// ============================================================================
// GLOBAL STATE
// ============================================================================
let globalProducts = [];
let globalCustomers = [];
let globalWarehouses = [];
let globalCostCenters = [];
let globalAccounts = [];
let globalUsers = [];
let globalRolePermissionMatrix = [];
let parsedImportRows = [];
let parsedImportRowNumbers = [];
let importPreviewPassed = false;
let globalInvoices = [];
let globalSalesOrders = [];
let globalSuppliers = [];
let globalPurchaseOrders = [];
let stockWarehouses = [];
let globalStockMovements = [];
let globalProductPrices = [];
let pricingFilterInitialized = false;
let globalJournalEntries = [];
let globalEmployees = [];
let globalPayroll = [];
let globalAuditLogs = [];
let globalSettings = {
    companyName: "مجموعة الأفق الذكية للتقنية والتجارة",
    taxNumber: "310458923100003",
    currencySymbol: "ج.م",
    companyLogoUrl: "https://images.unsplash.com/photo-1618005182384-a83a8bd57fbe?w=150&auto=format&fit=crop&q=80",
    phone: "+20 100 123 4567",
    email: "billing@alofoq-tech.com",
    address: "التجمع الخامس، القاهرة، مصر",
    commercialRegister: "CR-1049283"
};

// Pagination State
const pageState = {
    products: { current: 1, size: 8 },
    customers: { current: 1, size: 8 },
    warehouses: { current: 1, size: 8 },
    invoices: { current: 1, size: 8 },
    sales: { current: 1, size: 8 },
    suppliers: { current: 1, size: 8 },
    purchases: { current: 1, size: 8 },
    journal: { current: 1, size: 10 },
    accounts: { current: 1, size: 15 },
    employees: { current: 1, size: 8 },
    payroll: { current: 1, size: 8 },
    audit: { current: 1, size: 12 }
};

// Chart instances
let salesChartInst = null;
let stockChartInst = null;
let statusChartInst = null;
let warehouseChartInst = null;
let financeTrendChartInst = null;
let branchPerformanceChartInst = null;
let financeBreakdownChartInst = null;
let forecastChartInst = null;

// Toast Notifications
let lastToastSignature = '';
let lastToastAt = 0;

function showToast(message, type = 'success') {
    const container = document.getElementById('toastContainer');
    if (!container) return;
    message = translateEnglishText(message);
    const signature = `${type}:${String(message)}`;
    if (signature === lastToastSignature && Date.now() - lastToastAt < 1000) return;
    lastToastSignature = signature;
    lastToastAt = Date.now();
    const toast = document.createElement('div');
    const bg = type === 'success' ? 'bg-emerald-950/90 border-emerald-500/40 text-emerald-300' : 'bg-rose-950/90 border-rose-500/40 text-rose-300';
    const icon = type === 'success' ? 'fa-circle-check text-emerald-400' : 'fa-circle-exclamation text-rose-400';
    toast.className = `${bg} backdrop-blur-xl border px-4 py-3 rounded-xl shadow-2xl flex items-center gap-3 text-xs font-bold transition-all duration-300 pointer-events-auto transform translate-y-2 opacity-0`;
    const iconElement = document.createElement('i');
    iconElement.className = `fa-solid ${icon} text-base`;
    const messageElement = document.createElement('span');
    messageElement.textContent = String(message);
    toast.append(iconElement, messageElement);
    container.appendChild(toast);
    setTimeout(() => toast.classList.remove('translate-y-2', 'opacity-0'), 10);
    setTimeout(() => {
        toast.classList.add('opacity-0', '-translate-y-2');
        setTimeout(() => toast.remove(), 300);
    }, 4000);
}

function escapeHtml(value) {
    return String(value ?? '').replace(/[&<>"']/g, character => ({
        '&': '&amp;',
        '<': '&lt;',
        '>': '&gt;',
        '"': '&quot;',
        "'": '&#39;'
    }[character]));
}

function formatCurrency(value, currency = globalSettings.currencySymbol || 'د.ك') {
    const amount = Number(value);
    const currencyCode = { 'د.ك': 'KWD', 'ر.س': 'SAR', 'ج.م': 'EGP' }[currency] || currency || 'KWD';
    const formatted = Number.isFinite(amount)
        ? amount.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 3 })
        : '0.00';
    return `${formatted} ${currencyCode}`;
}

async function getApiErrorMessage(response, fallback) {
    const error = await response.json().catch(() => ({}));
    return translateEnglishText(error.message || error.title || fallback);
}

function setStatusMessage(elementId, message = '', isError = false) {
    const element = document.getElementById(elementId);
    if (!element) return;
    element.textContent = translateEnglishText(message);
    element.classList.toggle('hidden', !message);
    element.classList.toggle('text-rose-700', Boolean(message) && isError);
    element.classList.toggle('text-slate-500', Boolean(message) && !isError);
}

function getVal(obj, ...keys) {
    if (!obj || typeof obj !== 'object') return '';
    for (const key of keys) {
        if (obj[key] !== undefined && obj[key] !== null) return obj[key];
        const lowerKey = key.toLowerCase();
        for (const prop of Object.keys(obj)) {
            if (prop.toLowerCase() === lowerKey && obj[prop] !== undefined && obj[prop] !== null) {
                return obj[prop];
            }
        }
    }
    return '';
}

function closeModal(modalId) {
    const modal = document.getElementById(modalId);
    if (modal) modal.classList.add('hidden');
}

function paginate(items, stateKey) {
    const { current, size } = pageState[stateKey];
    const start = (current - 1) * size;
    return items.slice(start, start + size);
}

function renderPaginationControls(containerId, items, stateKey, changeFnName) {
    const container = document.getElementById(containerId);
    if (!container) return;
    const total = items.length;
    const { current, size } = pageState[stateKey];
    const totalPages = Math.ceil(total / size) || 1;
    container.innerHTML = `
        <span>Showing ${(current - 1) * size + 1}–${Math.min(current * size, total)} of ${total} records</span>
        <div class="flex gap-1.5">
            <button type="button" onclick="${changeFnName}(${current - 1})" ${current <= 1 ? 'disabled' : ''} class="px-2.5 py-1 bg-slate-800 hover:bg-slate-700 disabled:opacity-40 rounded-lg text-xs">Previous</button>
            <span class="px-3 py-1 bg-slate-900 border border-slate-800 rounded-lg text-xs font-mono font-bold">${current} / ${totalPages}</span>
            <button type="button" onclick="${changeFnName}(${current + 1})" ${current >= totalPages ? 'disabled' : ''} class="px-2.5 py-1 bg-slate-800 hover:bg-slate-700 disabled:opacity-40 rounded-lg text-xs">Next</button>
        </div>`;
}

// Section Switcher
function switchSection(sectionId, options = {}) {
    const activeSection = document.getElementById(`section-${sectionId}`);
    if (!activeSection) return;
    if (!isRoleAllowedForElement(activeSection)) {
        showToast('You do not have permission to open this module.', 'error');
        return;
    }

    const sections = ['dashboard', 'platform-tenants', 'sales', 'salesreps', 'coa', 'statements', 'finance', 'customers', 'products', 'warehouses', 'stock', 'pricing', 'forecast', 'purchases', 'hr', 'imports', 'costcenters', 'audit', 'settings', 'users'];
    sections.forEach(sec => {
        const el = document.getElementById(`section-${sec}`);
        if (el) el.classList.add('hidden');
        const btn = document.getElementById(`nav-${sec}`);
        if (btn?.classList.contains('side-nav-link')) btn.classList.remove('is-active');
        else if (btn) btn.className = "w-full flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-slate-400 hover:text-white hover:bg-slate-800/60 transition-all";
    });

    activeSection.classList.remove('hidden');
    currentSection = sectionId;

    const activeBtn = document.getElementById(`nav-${sectionId}`);
    if (activeBtn) {
        if (activeBtn.classList.contains('side-nav-link')) activeBtn.classList.add('is-active');
        else activeBtn.className = "w-full flex items-center gap-3 px-3.5 py-2.5 rounded-xl font-bold transition-all bg-gradient-to-r from-indigo-600 to-blue-600 text-white shadow-lg shadow-indigo-600/25";
    }

    const crumbs = {
        dashboard: ['Workspace', 'Executive Dashboard'],
        sales: ['Commercial', 'Sales Hub'],
        salesreps: ['Commercial', 'Sales Representative Performance'],
        coa: ['Accounting', 'Chart of Accounts'],
        statements: ['Accounting', 'Financial Statements'],
        finance: ['Accounting', 'Journal Entries'],
        customers: ['Commercial', 'Customers and Receivables'],
        products: ['Supply Chain', 'Product Catalog'],
        warehouses: ['Supply Chain', 'Warehouses'],
        stock: ['Supply Chain', 'Inventory and Stock Movements'],
        pricing: ['Commercial', 'Pricing Matrix'],
        forecast: ['Insights', 'Financial Forecasting'],
        purchases: ['Supply Chain', 'Purchases and Suppliers'],
        hr: ['People', 'Employees and Payroll'],
        imports: ['Administration', 'Data Import and Test Data'],
        costcenters: ['Accounting', 'Cost Centers'],
        audit: ['Administration', 'Audit Trail'],
        settings: ['Administration', 'Company Settings'],
        users: ['Administration', 'Users and Permissions']
    };
    const crumb = crumbs[sectionId] || ['النظام', sectionId];
    const cat = document.getElementById('breadcrumbCategory');
    const cur = document.getElementById('breadcrumbCurrent');
    const mcat = document.getElementById('mobileBreadcrumbCategory');
    const mcur = document.getElementById('mobileBreadcrumbCurrent');
    if (cat) cat.textContent = crumb[0];
    if (cur) cur.textContent = crumb[1];
    if (mcat) mcat.textContent = crumb[0];
    if (mcur) mcur.textContent = crumb[1];

    if (sectionId === 'dashboard') loadDashboardData();
    if (sectionId === 'products') loadProductsTable();
    if (sectionId === 'customers') loadCustomersTable();
    if (sectionId === 'warehouses') loadWarehousesTable(true);
    if (sectionId === 'stock') loadStockModule();
    if (sectionId === 'pricing') loadPricingMatrix();
    if (sectionId === 'forecast') loadFinanceForecast();
    if (sectionId === 'purchases') loadPurchasesModule();
    if (sectionId === 'hr') loadHrModule();
    if (sectionId === 'imports') initializeImportCenter();
    if (sectionId === 'salesreps') loadSalesRepPerformance();
    if (sectionId === 'sales') {
        if (options.docType) {
            const docFilter = document.getElementById('filterDocType');
            if (docFilter) docFilter.value = options.docType;
        }
        loadInvoicesTable();
        if (typeof loadSalesTable === 'function') loadSalesTable();
    }
    if (sectionId === 'coa') loadChartOfAccounts();
    if (sectionId === 'statements') {
        if (options.statementTab) {
            setStatementSubTab(options.statementTab);
        } else {
            loadFinancialStatements();
        }
    }
    if (sectionId === 'finance') loadFinanceData();
    if (sectionId === 'costcenters') loadCostCenters();
    if (sectionId === 'audit') loadAuditLogsTable();
    if (sectionId === 'settings') loadSettings();
    if (sectionId === 'users') loadUsersTable();
    if (sectionId === 'platform-tenants') loadPlatformTenants();
}

// ============================================================================
// MODULES HUB / APP LAUNCHER
// ============================================================================
function toggleModulesHub() {
    const overlay = document.getElementById('modulesHubOverlay');
    if (!overlay) return;
    const willOpen = overlay.classList.contains('hidden');
    overlay.classList.toggle('hidden', !willOpen);
    if (willOpen) {
        const search = document.getElementById('modulesHubSearch');
        if (search) {
            search.value = '';
            filterModulesHub();
            search.focus();
        }
    }
}

function closeModulesHub() {
    const overlay = document.getElementById('modulesHubOverlay');
    if (overlay) overlay.classList.add('hidden');
}

function handleHubOverlayClick(event) {
    if (event.target && event.target.id === 'modulesHubOverlay') {
        closeModulesHub();
    }
}

function isRoleAllowedForElement(element, role = currentUserRole) {
    if (element.getAttribute('data-admin-only') === 'true' && role !== 'Admin') return false;
    const module = element.getAttribute('data-permission-module');
    const action = element.getAttribute('data-permission-action');
    if (module && action && globalRolePermissionMatrix.length) {
        const permission = globalRolePermissionMatrix.find(row =>
            row.role === role && row.module === module && row.action === action);
        if (permission) return !!permission.isAllowed;
    }

    const allowed = (element.getAttribute('data-role-allowed') || '')
        .split(',')
        .map(r => r.trim())
        .filter(Boolean);
    return allowed.length === 0 || role === 'Admin' || allowed.includes(role);
}

async function loadFrontendRolePermissions() {
    try {
        const response = await apiFetch(`${API_URL}/RolePermissions`);
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر تحميل صلاحيات الدور الحالي.'));
        globalRolePermissionMatrix = await response.json();
    } catch (error) {
        console.error(error);
        showToast(error.message || 'تعذر تحميل صلاحيات الدور الحالي.', 'error');
    }
}

function filterModulesHub() {
    const query = (document.getElementById('modulesHubSearch')?.value || '').trim().toLowerCase();
    const categories = document.querySelectorAll('#modulesHubGrid .hub-category');

    categories.forEach(category => {
        if (!isRoleAllowedForElement(category)) {
            category.classList.add('hidden');
            return;
        }

        let visibleTiles = 0;
        category.querySelectorAll('.hub-tile').forEach(tile => {
            const roleAllowed = isRoleAllowedForElement(tile);
            const keywords = `${tile.getAttribute('data-keywords') || ''} ${tile.textContent || ''}`.toLowerCase();
            const matches = !query || keywords.includes(query);
            const show = roleAllowed && matches;
            tile.classList.toggle('hidden', !show);
            if (show) visibleTiles += 1;
        });
        category.classList.toggle('hidden', visibleTiles === 0);
    });
}

function navigateFromHub(sectionId, options = {}) {
    closeModulesHub();
    switchSection(sectionId, options);
}

function openGlobalSearch() {
    const globalSearch = document.getElementById('globalSearch');
    const hubSearch = document.getElementById('modulesHubSearch');
    const overlay = document.getElementById('modulesHubOverlay');
    if (!overlay || !hubSearch) return;
    if (overlay.classList.contains('hidden')) toggleModulesHub();
    hubSearch.value = globalSearch?.value || '';
    filterModulesHub();
    hubSearch.focus();
}

document.addEventListener('keydown', event => {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
        event.preventDefault();
        toggleModulesHub();
    }
    if (event.key === 'Escape') {
        closeModulesHub();
    }
});

// =========================================================================
// 1. CHART OF ACCOUNTS (COA) ENGINE
// =========================================================================
let coaViewMode = 'tree'; // 'tree' or 'table'

async function loadChartOfAccounts() {
    try {
        const res = await apiFetch(`${API_URL}/Accounts`);
        if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل دليل الحسابات.'));
        globalAccounts = await res.json();
        renderChartOfAccounts();
    } catch (e) {
        console.error(e);
        showToast(e.message || "تعذر تحميل دليل الحسابات", "error");
    }
}

function setCoaViewMode(mode) {
    coaViewMode = mode;
    document.getElementById('coaTreeContainer').classList.toggle('hidden', mode !== 'tree');
    document.getElementById('coaTableContainer').classList.toggle('hidden', mode !== 'table');
    document.getElementById('btnCoaTree').className = mode === 'tree' ? 'px-3 py-1.5 rounded-xl text-xs font-bold bg-indigo-600 text-white' : 'px-3 py-1.5 rounded-xl text-xs font-bold bg-slate-800 text-slate-400 hover:text-white';
    document.getElementById('btnCoaTable').className = mode === 'table' ? 'px-3 py-1.5 rounded-xl text-xs font-bold bg-indigo-600 text-white' : 'px-3 py-1.5 rounded-xl text-xs font-bold bg-slate-800 text-slate-400 hover:text-white';
    renderChartOfAccounts();
}

function renderChartOfAccounts() {
    const q = (document.getElementById('searchAccounts')?.value || '').toLowerCase();
    const typeFilter = document.getElementById('filterAccountType')?.value || '';
    
    let filtered = globalAccounts.filter(a => {
        const matchesQ = !q || a.accountCode.toLowerCase().includes(q) || a.accountNameAr.toLowerCase().includes(q) || a.accountNameEn.toLowerCase().includes(q);
        const matchesType = !typeFilter || a.accountType === typeFilter;
        return matchesQ && matchesType;
    });

    if (coaViewMode === 'table') {
        renderCoaTable(filtered);
    } else {
        renderCoaTree(globalAccounts);
    }
}

function renderCoaTree(all) {
    const container = document.getElementById('coaTreeContent');
    if (!container) return;
    
    // Group hierarchy: roots (ParentAccountId == null)
    const roots = all.filter(a => !a.parentAccountId);
    const childrenMap = {};
    all.forEach(a => {
        if (a.parentAccountId) {
            childrenMap[a.parentAccountId] = childrenMap[a.parentAccountId] || [];
            childrenMap[a.parentAccountId].push(a);
        }
    });

    function buildNodeHtml(node, depth = 0) {
        const children = childrenMap[node.accountID] || [];
        const hasKids = children.length > 0;
        const indent = depth * 24;
        const typeColors = {
            'Asset': 'text-cyan-400 border-cyan-500/30 bg-cyan-500/10',
            'Liability': 'text-amber-400 border-amber-500/30 bg-amber-500/10',
            'Equity': 'text-purple-400 border-purple-500/30 bg-purple-500/10',
            'Revenue': 'text-emerald-400 border-emerald-500/30 bg-emerald-500/10',
            'Expense': 'text-rose-400 border-rose-500/30 bg-rose-500/10'
        };
        const badgeClass = typeColors[node.accountType] || 'text-slate-400 border-slate-500/30 bg-slate-500/10';

        let html = `
        <div class="border-b border-slate-800/40 hover:bg-slate-900/50 transition">
            <div class="flex items-center justify-between p-3" style="padding-right: ${indent + 12}px">
                <div class="flex items-center gap-3">
                    <span class="w-6 text-center text-slate-500">
                        ${hasKids ? '<i class="fa-solid fa-folder-tree text-indigo-400"></i>' : '<i class="fa-regular fa-file-lines text-slate-400"></i>'}
                    </span>
                    <span class="font-mono text-xs font-bold text-indigo-300 tracking-wider">${node.accountCode}</span>
                    <span class="text-sm font-bold text-white">${escapeHtml(node.accountNameEn || node.accountNameAr)}</span>
                    <span class="px-2 py-0.5 rounded-full text-[10px] font-bold border ${badgeClass}">${node.accountType}</span>
                    <span class="px-2 py-0.5 rounded-full text-[10px] font-bold ${node.normalBalance === 'Debit' ? 'bg-emerald-500/10 text-emerald-400 border border-emerald-500/20' : 'bg-amber-500/10 text-amber-400 border border-amber-500/20'}">${node.normalBalance === 'Debit' ? 'Debit balance' : 'Credit balance'}</span>
                    ${!node.isPostingAllowed ? '<span class="px-1.5 py-0.5 rounded text-[9px] bg-slate-800 text-slate-400 font-bold">Group</span>' : '<span class="px-1.5 py-0.5 rounded text-[9px] bg-emerald-500/20 text-emerald-300 font-bold">Posting enabled</span>'}
                </div>
                <div class="flex items-center gap-2">
                    <button type="button" onclick="openAccountModal(null, ${node.accountID})" class="text-xs bg-indigo-500/10 text-indigo-400 hover:bg-indigo-500/20 border border-indigo-500/20 px-2 py-1 rounded-lg font-bold" title="Add child account">+ Child</button>
                    <button type="button" onclick="openAccountModal(${node.accountID})" class="text-xs bg-slate-800 text-slate-300 hover:text-white px-2 py-1 rounded-lg font-bold">Edit</button>
                    <button type="button" onclick="deleteAccount(${node.accountID})" class="text-xs bg-rose-500/10 text-rose-400 hover:bg-rose-500/20 border border-rose-500/20 px-2 py-1 rounded-lg font-bold">Delete</button>
                </div>
            </div>
        </div>`;

        if (hasKids) {
            children.forEach(c => { html += buildNodeHtml(c, depth + 1); });
        }
        return html;
    }

    container.innerHTML = roots.map(r => buildNodeHtml(r, 0)).join('');
}

function renderCoaTable(list) {
    const tbody = document.getElementById('coaTableBody');
    if (!tbody) return;
    const paged = paginate(list, 'accounts');
    if (!paged || paged.length === 0) {
        tbody.innerHTML = `<tr><td colspan="7" class="p-8 text-center text-slate-500 font-semibold">لا توجد حسابات مطابقة للبحث</td></tr>`;
    } else {
        tbody.innerHTML = paged.map(a => `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40">
                <td class="p-3 font-mono font-bold text-indigo-400">${a.accountCode}</td>
                <td class="p-3 text-white font-bold">${escapeHtml(a.accountNameEn || a.accountNameAr)}</td>
                <td class="p-3 text-slate-400 text-xs font-sans">${a.accountNameEn || '-'}</td>
                <td class="p-3"><span class="px-2 py-0.5 rounded-full text-[10px] font-bold border border-slate-700 bg-slate-800">${a.accountType}</span></td>
                <td class="p-3 text-xs font-bold ${a.normalBalance === 'Debit' ? 'text-emerald-400' : 'text-amber-400'}">${a.normalBalance}</td>
                <td class="p-3 text-xs">${a.isPostingAllowed ? '<span class="text-emerald-400">نعم (حساب فرعي)</span>' : '<span class="text-slate-500">لا (حساب رئيسي)</span>'}</td>
                <td class="p-3 text-center space-x-1.5 space-x-reverse">
                    <button type="button" onclick="openAccountModal(${a.accountID})" class="bg-indigo-500/10 text-indigo-400 hover:bg-indigo-500/20 border border-indigo-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">تعديل</button>
                    <button type="button" onclick="deleteAccount(${a.accountID})" class="bg-rose-500/10 text-rose-400 hover:bg-rose-500/20 border border-rose-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">حذف</button>
                </td>
            </tr>`).join('');
    }
    renderPaginationControls('coaPagination', list, 'accounts', 'changeCoaPage');
}

function changeCoaPage(p) {
    pageState.accounts.current = p;
    renderChartOfAccounts();
}

function openAccountModal(accountId = null, parentAccountId = null) {
    const parentSelect = document.getElementById('accParentId');
    parentSelect.innerHTML = '<option value="">-- حساب رئيسي مستقل (لا يوجد أصل) --</option>' + 
        globalAccounts.map(a => `<option value="${a.accountID}">${escapeHtml(a.accountCode)} - ${escapeHtml(a.accountNameEn || a.accountNameAr)}</option>`).join('');

    if (accountId) {
        const a = globalAccounts.find(x => x.accountID === accountId);
        if (!a) return;
        document.getElementById('accModalTitle').innerText = `تعديل الحساب: ${a.accountNameAr}`;
        document.getElementById('accId').value = a.accountID;
        document.getElementById('accCode').value = a.accountCode;
        document.getElementById('accNameAr').value = a.accountNameAr;
        document.getElementById('accNameEn').value = a.accountNameEn || '';
        document.getElementById('accType').value = a.accountType;
        document.getElementById('accNormalBalance').value = a.normalBalance;
        document.getElementById('accParentId').value = a.parentAccountId || '';
        document.getElementById('accIsPostingAllowed').checked = a.isPostingAllowed;
        document.getElementById('accIsActive').checked = a.isActive;
    } else {
        document.getElementById('accModalTitle').innerText = 'إضافة حساب جديد لدليل الحسابات';
        document.getElementById('accId').value = '';
        document.getElementById('accCode').value = '';
        document.getElementById('accNameAr').value = '';
        document.getElementById('accNameEn').value = '';
        document.getElementById('accType').value = 'Asset';
        document.getElementById('accNormalBalance').value = 'Debit';
        document.getElementById('accParentId').value = parentAccountId || '';
        document.getElementById('accIsPostingAllowed').checked = true;
        document.getElementById('accIsActive').checked = true;
    }
    document.getElementById('accountModal').classList.remove('hidden');
}

async function handleAccountSubmit(e) {
    e.preventDefault();
    const idVal = document.getElementById('accId').value;
    const parentVal = document.getElementById('accParentId').value;
    const payload = {
        accountCode: document.getElementById('accCode').value.trim(),
        accountNameAr: document.getElementById('accNameAr').value.trim(),
        accountNameEn: document.getElementById('accNameEn').value.trim(),
        accountType: document.getElementById('accType').value,
        normalBalance: document.getElementById('accNormalBalance').value,
        parentAccountId: parentVal ? parseInt(parentVal, 10) : null,
        isPostingAllowed: document.getElementById('accIsPostingAllowed').checked,
        isActive: document.getElementById('accIsActive').checked
    };

    let url = `${API_URL}/Accounts`;
    let method = 'POST';
    if (idVal && idVal !== "0") {
        const cleanId = parseInt(idVal, 10);
        payload.accountID = cleanId;
        url = `${API_URL}/Accounts/${cleanId}`;
        method = 'PUT';
    }

    try {
        const res = await apiFetch(url, {
            method,
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        if (res.ok || res.status === 204) {
            closeModal('accountModal');
            showToast(method === 'POST' ? "تمت إضافة الحساب بنجاح" : "تم تعديل الحساب بنجاح", "success");
            await loadChartOfAccounts();
        } else {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "تعذر حفظ الحساب", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء حفظ الحساب", "error");
    }
}

async function deleteAccount(id) {
    if (!confirm(`هل أنت متأكد من حذف الحساب رقم #${id}؟`)) return;
    try {
        const res = await apiFetch(`${API_URL}/Accounts/${id}`, { method: 'DELETE' });
        if (res.ok || res.status === 204) {
            showToast("تم حذف الحساب بنجاح", "success");
            await loadChartOfAccounts();
        } else {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "تعذر حذف الحساب", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء حذف الحساب", "error");
    }
}

// =========================================================================
// 2. FINANCIAL STATEMENTS ENGINE (TRIAL BALANCE & INCOME STATEMENT)
// =========================================================================
let statementSubTab = 'tb'; // 'tb' (Trial Balance), 'is' (Income Statement), 'bs' (Balance Sheet)
let lastTrialBalance = null;
let lastIncomeStatement = null;
let lastBalanceSheet = null;

function setStatementSubTab(tab) {
    statementSubTab = tab;
    document.getElementById('tbViewContainer')?.classList.toggle('hidden', tab !== 'tb');
    document.getElementById('isViewContainer')?.classList.toggle('hidden', tab !== 'is');
    document.getElementById('bsViewContainer')?.classList.toggle('hidden', tab !== 'bs');

    const activeClass = 'px-4 py-2 rounded-xl text-xs font-bold bg-blue-600 text-white';
    const idleClass = 'px-4 py-2 rounded-xl text-xs font-bold bg-slate-100 text-slate-600 hover:text-slate-900 border border-slate-200';
    const buttons = { tb: 'btnSubTabTb', is: 'btnSubTabIs', bs: 'btnSubTabBs' };
    Object.entries(buttons).forEach(([key, id]) => {
        const button = document.getElementById(id);
        if (button) button.className = key === tab ? activeClass : idleClass;
    });

    loadFinancialStatements();
}

async function loadFinancialStatements() {
    const startInput = document.getElementById('statementsStartDate');
    const endInput = document.getElementById('statementsEndDate');
    if (endInput && !endInput.value) {
        endInput.value = new Date().toISOString().slice(0, 10);
    }

    const start = startInput?.value;
    const end = endInput?.value;
    let params = '';
    if (start) params += `startDate=${encodeURIComponent(start)}&`;
    if (end) params += `endDate=${encodeURIComponent(end)}&`;

    const refreshButton = document.getElementById('btnRefreshStatements');
    if (refreshButton) refreshButton.disabled = true;
    setStatusMessage('statementsStatus', 'Loading the financial statement...');
    try {
        if (statementSubTab === 'tb') {
            const res = await apiFetch(`${API_URL}/Finance/TrialBalance?${params}`);
            if (!res.ok) throw new Error(await getApiErrorMessage(res, 'Could not load the trial balance.'));
            renderTrialBalance(await res.json());
        } else if (statementSubTab === 'is') {
            const res = await apiFetch(`${API_URL}/Finance/IncomeStatement?${params}`);
            if (!res.ok) throw new Error(await getApiErrorMessage(res, 'Could not load the income statement.'));
            renderIncomeStatement(await res.json());
        } else {
            const asOf = end || new Date().toISOString().slice(0, 10);
            const res = await apiFetch(`${API_URL}/Finance/BalanceSheet?asOfDate=${encodeURIComponent(asOf)}`);
            if (!res.ok) throw new Error(await getApiErrorMessage(res, 'Could not load the balance sheet.'));
            renderBalanceSheet(await res.json());
        }
        setStatusMessage('statementsStatus', 'Report loaded for the selected date range and branch.');
    } catch (error) {
        console.error(error);
        const label = statementSubTab === 'tb' ? 'trial balance' : statementSubTab === 'is' ? 'income statement' : 'balance sheet';
        setStatusMessage('statementsStatus', error.message || `Could not load the ${label}.`, true);
    } finally {
        if (refreshButton) refreshButton.disabled = false;
    }
}

function renderTrialBalance(data) {
    lastTrialBalance = data;
    const tbody = document.getElementById('tbTableBody');
    if (!tbody) return;

    if (!data.accounts || data.accounts.length === 0) {
        tbody.innerHTML = `<tr><td colspan="7" class="p-8 text-center text-slate-500 font-semibold">No activity for the selected period</td></tr>`;
    } else {
        tbody.innerHTML = data.accounts.map(a => `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40">
                <td class="p-3 font-mono font-bold text-indigo-400">${a.accountCode}</td>
                <td class="p-3 text-white font-bold">${escapeHtml(a.accountNameEn || a.accountNameAr)}</td>
                <td class="p-3"><span class="px-2 py-0.5 rounded text-[10px] bg-slate-800 text-slate-400 font-bold">${a.accountType}</span></td>
                <td class="p-3 text-xs font-mono" dir="ltr">${a.openingDebit > 0 ? formatCurrency(a.openingDebit) : '-'} / ${a.openingCredit > 0 ? formatCurrency(a.openingCredit) : '-'}</td>
                <td class="p-3 text-xs font-mono text-emerald-400" dir="ltr">${a.periodDebit > 0 ? formatCurrency(a.periodDebit) : '-'}</td>
                <td class="p-3 text-xs font-mono text-amber-400" dir="ltr">${a.periodCredit > 0 ? formatCurrency(a.periodCredit) : '-'}</td>
                <td class="p-3 text-xs font-mono font-bold ${a.endingDebit > 0 ? 'text-emerald-400' : 'text-amber-400'}" dir="ltr">${a.endingDebit > 0 ? `${formatCurrency(a.endingDebit)} (Debit)` : `${formatCurrency(a.endingCredit)} (Credit)`}</td>
            </tr>`).join('');
    }

    document.getElementById('tbTotalDebit').innerText = formatCurrency(data.totalDebit);
    document.getElementById('tbTotalCredit').innerText = formatCurrency(data.totalCredit);
    const badge = document.getElementById('tbBalancedBadge');
    if (data.isBalanced) {
        badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-emerald-500/20 text-emerald-400 border border-emerald-500/30 flex items-center gap-1.5';
        badge.innerHTML = '<i class="fa-solid fa-circle-check"></i> Balanced (Debit = Credit)';
    } else {
        badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-rose-500/20 text-rose-400 border border-rose-500/30 flex items-center gap-1.5';
        badge.textContent = `Out of balance (difference: ${formatCurrency(Math.abs(data.totalDebit - data.totalCredit))})`;
    }
}

function renderIncomeStatement(data) {
    lastIncomeStatement = data;
    document.getElementById('isTotalRevenue').innerText = formatCurrency(data.totalRevenue);
    document.getElementById('isTotalCogs').innerText = formatCurrency(data.totalCogs);
    document.getElementById('isGrossProfit').innerText = formatCurrency(data.grossProfit);
    document.getElementById('isGrossMargin').innerText = `Gross Margin: ${data.grossMarginPercent}%`;
    document.getElementById('isTotalExpenses').innerText = formatCurrency(data.totalOperatingExpenses);
    document.getElementById('isNetIncome').innerText = formatCurrency(data.netIncome);
    document.getElementById('isNetMargin').innerText = `Net Profit Margin: ${data.netProfitMarginPercent}%`;

    const netBox = document.getElementById('isNetBox');
    if (netBox) {
        netBox.className = data.netIncome >= 0 ? "glass-card p-5 rounded-2xl border-emerald-500/30 bg-emerald-950/20" : "glass-card p-5 rounded-2xl border-rose-500/30 bg-rose-950/20";
    }

    const revList = document.getElementById('isRevenueList');
    revList.innerHTML = (data.revenues && data.revenues.length) ? data.revenues.map(r => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${r.accountCode} - ${escapeHtml(r.accountNameEn || r.accountName)}</span>
            <span class="font-mono text-emerald-400 font-bold" dir="ltr">${formatCurrency(r.amount)}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">No revenue items</p>';

    const cogsList = document.getElementById('isCogsList');
    cogsList.innerHTML = (data.costOfGoodsSold && data.costOfGoodsSold.length) ? data.costOfGoodsSold.map(c => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${c.accountCode} - ${escapeHtml(c.accountNameEn || c.accountName)}</span>
            <span class="font-mono text-amber-400 font-bold" dir="ltr">${formatCurrency(c.amount)}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">No cost of goods sold</p>';

    const expList = document.getElementById('isExpenseList');
    expList.innerHTML = (data.operatingExpenses && data.operatingExpenses.length) ? data.operatingExpenses.map(e => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${e.accountCode} - ${escapeHtml(e.accountNameEn || e.accountName)}</span>
            <span class="font-mono text-rose-400 font-bold" dir="ltr">${formatCurrency(e.amount)}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">No operating expenses</p>';
}

function renderBalanceSheet(data) {
    lastBalanceSheet = data;
    const fmt = value => formatCurrency(value);

    const setText = (id, text) => {
        const el = document.getElementById(id);
        if (el) el.textContent = text;
    };

    setText('bsTotalAssets', fmt(data.totalAssets));
    setText('bsTotalLiabilities', fmt(data.totalLiabilities));
    setText('bsTotalEquity', fmt(data.totalEquity));
    setText('bsAsOfLabel', data.asOfDate ? String(data.asOfDate).slice(0, 10) : '');

    const badge = document.getElementById('bsBalanceBadge');
    if (badge) {
        if (data.isBalanced) {
            badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-emerald-50 text-emerald-700 border border-emerald-200';
            badge.textContent = 'Balanced (Assets = Liabilities + Equity)';
        } else {
            badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-rose-50 text-rose-700 border border-rose-200';
            badge.textContent = `Out of balance — difference: ${fmt(data.difference)}`;
        }
    }

    const renderItems = (containerId, items, amountClass) => {
        const container = document.getElementById(containerId);
        if (!container) return;
        if (!items || items.length === 0) {
            container.innerHTML = '<p class="text-slate-500 text-xs py-2">No items in this section</p>';
            return;
        }
        container.innerHTML = items.map(item => `
            <div class="flex justify-between gap-3 py-2 border-b border-slate-100 text-xs">
                <span class="text-slate-700 font-bold">${item.accountCode} - ${escapeHtml(item.accountNameEn || item.accountName)}</span>
                <span class="font-mono font-black ${amountClass}">${fmt(item.amount)}</span>
            </div>`).join('');
    };

    renderItems('bsAssetsList', data.assets, 'text-emerald-700');
    renderItems('bsLiabilitiesList', data.liabilities, 'text-rose-700');
    renderItems('bsEquityList', data.equity, 'text-blue-700');
}

// =========================================================================
// 3. BALANCED DOUBLE-ENTRY JOURNAL ENGINE
// =========================================================================
let currentVoucherLines = [];

function openJournalVoucherModal() {
    document.getElementById('jvModalTitle').innerText = 'إنشاء قيد يومية متزن (Double-Entry Voucher)';
    document.getElementById('jvDate').value = new Date().toISOString().slice(0, 10);
    document.getElementById('jvDescription').value = '';
    document.getElementById('jvRefNumber').value = `JV-${new Date().getFullYear()}${String(new Date().getMonth() + 1).padStart(2, '0')}-${Math.floor(Math.random() * 9000 + 1000)}`;
    document.getElementById('jvType').value = 'General';
    
    currentVoucherLines = [
        { accountId: '', debit: 0, credit: 0, description: '', costCenterId: '' },
        { accountId: '', debit: 0, credit: 0, description: '', costCenterId: '' }
    ];
    renderVoucherLines();
    document.getElementById('journalVoucherModal').classList.remove('hidden');
}

function addVoucherLine() {
    currentVoucherLines.push({ accountId: '', debit: 0, credit: 0, description: '', costCenterId: '' });
    renderVoucherLines();
}

function removeVoucherLine(idx) {
    if (currentVoucherLines.length <= 2) {
        showToast("يجب أن يحتوي القيد على طرفين على الأقل (مدين ودائن)", "error");
        return;
    }
    currentVoucherLines.splice(idx, 1);
    renderVoucherLines();
}

function renderVoucherLines() {
    const tbody = document.getElementById('jvLinesTableBody');
    if (!tbody) return;

    const postingAccounts = globalAccounts.filter(a => a.isPostingAllowed && a.isActive);

    tbody.innerHTML = currentVoucherLines.map((line, idx) => `
        <tr class="border-b border-slate-800/60">
            <td class="p-2 w-10 text-center font-mono text-xs text-slate-500">${idx + 1}</td>
            <td class="p-2">
                <select onchange="updateVoucherLine(${idx}, 'accountId', this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-white">
                    <option value="">-- اختر الحساب --</option>
                    ${postingAccounts.map(a => `<option value="${a.accountID}" ${String(line.accountId) === String(a.accountID) ? 'selected' : ''}>${a.accountCode} - ${a.accountNameAr} (${a.accountType})</option>`).join('')}
                </select>
            </td>
            <td class="p-2 w-32">
                <input type="number" step="0.01" value="${line.debit || ''}" placeholder="0.00" oninput="updateVoucherLine(${idx}, 'debit', this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-emerald-400 font-mono font-bold">
            </td>
            <td class="p-2 w-32">
                <input type="number" step="0.01" value="${line.credit || ''}" placeholder="0.00" oninput="updateVoucherLine(${idx}, 'credit', this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-amber-400 font-mono font-bold">
            </td>
            <td class="p-2">
                <input type="text" value="${line.description || ''}" placeholder="شرح السطر..." oninput="updateVoucherLine(${idx}, 'description', this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-white">
            </td>
            <td class="p-2 w-36">
                <select onchange="updateVoucherLine(${idx}, 'costCenterId', this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-slate-300">
                    <option value="">-- اختياري --</option>
                    ${globalCostCenters.map(cc => `<option value="${cc.costCenterID}" ${String(line.costCenterId) === String(cc.costCenterID) ? 'selected' : ''}>${cc.code} - ${cc.name}</option>`).join('')}
                </select>
            </td>
            <td class="p-2 w-10 text-center">
                <button type="button" onclick="removeVoucherLine(${idx})" class="text-rose-400 hover:text-rose-300 text-xs"><i class="fa-solid fa-trash-can"></i></button>
            </td>
        </tr>`).join('');

    calculateVoucherBalance();
}

function updateVoucherLine(idx, field, value) {
    if (field === 'debit') {
        currentVoucherLines[idx].debit = parseFloat(value) || 0;
        if (currentVoucherLines[idx].debit > 0) currentVoucherLines[idx].credit = 0;
    } else if (field === 'credit') {
        currentVoucherLines[idx].credit = parseFloat(value) || 0;
        if (currentVoucherLines[idx].credit > 0) currentVoucherLines[idx].debit = 0;
    } else {
        currentVoucherLines[idx][field] = value;
    }
    calculateVoucherBalance();
}

function calculateVoucherBalance() {
    const totalDebit = currentVoucherLines.reduce((s, l) => s + (parseFloat(l.debit) || 0), 0);
    const totalCredit = currentVoucherLines.reduce((s, l) => s + (parseFloat(l.credit) || 0), 0);
    const diff = Math.abs(totalDebit - totalCredit);
    const isBalanced = diff < 0.009 && totalDebit > 0;

    document.getElementById('jvTotalDebit').innerText = `${totalDebit.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('jvTotalCredit').innerText = `${totalCredit.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('jvDifference').innerText = `${diff.toFixed(2)} ${globalSettings.currencySymbol}`;

    const statusBadge = document.getElementById('jvBalanceStatus');
    const submitBtn = document.getElementById('btnSubmitVoucher');

    if (isBalanced) {
        statusBadge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-emerald-500/20 text-emerald-400 border border-emerald-500/30 flex items-center gap-1.5';
        statusBadge.innerHTML = '<i class="fa-solid fa-circle-check"></i> متزن ومطابق للمصادقة';
        if (submitBtn) submitBtn.disabled = false;
    } else {
        statusBadge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-rose-500/20 text-rose-400 border border-rose-500/30 flex items-center gap-1.5';
        statusBadge.innerHTML = `<i class="fa-solid fa-triangle-exclamation"></i> غير متزن (الفرق: ${diff.toFixed(2)})`;
        if (submitBtn) submitBtn.disabled = true;
    }
}

async function handleVoucherSubmit(e) {
    e.preventDefault();
    const totalDebit = currentVoucherLines.reduce((s, l) => s + (parseFloat(l.debit) || 0), 0);
    const totalCredit = currentVoucherLines.reduce((s, l) => s + (parseFloat(l.credit) || 0), 0);

    if (Math.abs(totalDebit - totalCredit) > 0.009 || totalDebit <= 0) {
        showToast("لا يمكن ترحيل قيد غير متزن أو بمبلغ صفر", "error");
        return;
    }

    const payload = {
        entryNumber: document.getElementById('jvRefNumber').value.trim(),
        transactionDate: document.getElementById('jvDate').value,
        description: document.getElementById('jvDescription').value.trim(),
        type: document.getElementById('jvType').value,
        referenceNumber: document.getElementById('jvRefNumber').value.trim(),
        sourceDocument: 'Manual',
        createdBy: currentUserRole,
        lines: currentVoucherLines.map(l => ({
            accountID: parseInt(l.accountId, 10),
            debit: parseFloat(l.debit) || 0,
            credit: parseFloat(l.credit) || 0,
            description: l.description ? l.description.trim() : null,
            costCenterID: l.costCenterId ? parseInt(l.costCenterId, 10) : null
        }))
    };

    try {
        const res = await apiFetch(`${API_URL}/Finance/JournalVouchers`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });

        if (res.ok) {
            closeModal('journalVoucherModal');
            showToast("تم ترحيل قيد اليومية المتزن بنجاح", "success");
            await loadFinanceData();
            await loadChartOfAccounts();
        } else {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "فشل ترحيل القيد المحاسبي", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء ترحيل القيد", "error");
    }
}

async function viewVoucherDetails(id) {
    try {
        const res = await apiFetch(`${API_URL}/Finance/JournalVouchers/${id}`);
        if (!res.ok) throw new Error();
        const v = await res.json();

        document.getElementById('vdNumber').innerText = v.entryNumber || `#${v.entryID}`;
        document.getElementById('vdDate').innerText = v.transactionDate ? new Date(v.transactionDate).toISOString().slice(0, 10) : '-';
        document.getElementById('vdDesc').innerText = v.description;
        document.getElementById('vdType').innerText = v.type;
        document.getElementById('vdStatus').innerText = v.status || 'Posted';
        document.getElementById('vdRef').innerText = v.referenceNumber || '-';
        document.getElementById('vdCreatedBy').innerText = v.createdBy || '-';

        const tbody = document.getElementById('vdLinesBody');
        tbody.innerHTML = (v.lines || []).map((l, idx) => `
            <tr class="border-b border-slate-800/40">
                <td class="p-2 text-center text-xs text-slate-500">${idx + 1}</td>
                <td class="p-2 text-xs font-mono font-bold text-indigo-400">${l.account?.accountCode || l.accountID}</td>
                <td class="p-2 text-xs font-bold text-white">${l.account?.accountNameAr || '-'}</td>
                <td class="p-2 text-xs font-mono text-emerald-400 font-bold">${l.debit > 0 ? l.debit.toFixed(2) : '-'}</td>
                <td class="p-2 text-xs font-mono text-amber-400 font-bold">${l.credit > 0 ? l.credit.toFixed(2) : '-'}</td>
                <td class="p-2 text-xs text-slate-300">${l.description || '-'}</td>
                <td class="p-2 text-xs text-slate-400">${l.costCenter?.name || '-'}</td>
            </tr>`).join('');

        const reverseBtn = document.getElementById('btnReverseVoucher');
        if (reverseBtn) {
            reverseBtn.style.display = v.status === 'Reversed' ? 'none' : 'inline-flex';
            reverseBtn.onclick = () => reverseJournalVoucher(v.entryID);
        }

        document.getElementById('voucherDetailsModal').classList.remove('hidden');
    } catch (e) {
        showToast("تعذر تحميل تفاصيل القيد", "error");
    }
}

async function reverseJournalVoucher(id) {
    const reason = prompt("يرجى كتابة سبب عكس القيد المحاسبي:", "تصحيح خطأ إدخال");
    if (!reason) return;

    try {
        const res = await apiFetch(`${API_URL}/Finance/JournalVouchers/${id}/Reverse?reason=${encodeURIComponent(reason)}`, {
            method: 'POST'
        });
        if (res.ok) {
            closeModal('voucherDetailsModal');
            showToast("تم عكس القيد المحاسبي بنجاح وإنشاء قيد عكسي", "success");
            await loadFinanceData();
        } else {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "فشل عكس القيد", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء عكس القيد", "error");
    }
}

// =========================================================================
// 4. COMMERCIAL INVOICES & SALES CYCLE ENGINE
// =========================================================================
let currentInvoiceLines = [];
let invoicePricingCustomerId = null;
let printFormatMode = 'A4'; // 'A4' or 'thermal'
let currentActivePrintData = null;

async function loadInvoicesTable() {
    try {
        const docType = document.getElementById('filterDocType')?.value || '';
        const status = document.getElementById('filterInvoiceStatus')?.value || '';
        const search = document.getElementById('searchInvoices')?.value || '';
        const start = document.getElementById('invoiceStartDate')?.value || '';
        const end = document.getElementById('invoiceEndDate')?.value || '';

        let url = `${API_URL}/Invoices?`;
        if (docType) url += `documentType=${encodeURIComponent(docType)}&`;
        if (status) url += `status=${encodeURIComponent(status)}&`;
        if (search) url += `search=${encodeURIComponent(search)}&`;
        if (start) url += `startDate=${encodeURIComponent(start)}&`;
        if (end) url += `endDate=${encodeURIComponent(end)}&`;

        const res = await apiFetch(url);
        if (!res.ok) throw new Error();
        globalInvoices = await res.json();
        renderInvoices(globalInvoices);
        updateInvoiceStats(globalInvoices);
    } catch (e) {
        console.error(e);
        showToast("تعذر تحميل الفواتير التجارية", "error");
    }
}

function updateInvoiceStats(list) {
    const totalSales = list.filter(i => i.documentType === 'Invoice' && i.status !== 'Voided/Returned').reduce((s, i) => s + i.grandTotal, 0);
    const totalPaid = list.reduce((s, i) => s + i.paidAmount, 0);
    const totalDue = list.filter(i => i.documentType === 'Invoice').reduce((s, i) => s + i.remainingBalance, 0);

    const elSales = document.getElementById('invStatsTotalSales');
    const elPaid = document.getElementById('invStatsTotalPaid');
    const elDue = document.getElementById('invStatsTotalDue');
    const elCount = document.getElementById('invStatsCount');

    if (elSales) elSales.innerText = formatCurrency(totalSales);
    if (elPaid) elPaid.innerText = formatCurrency(totalPaid);
    if (elDue) elDue.innerText = formatCurrency(totalDue);
    if (elCount) elCount.innerText = list.length;
}

function renderInvoices(list) {
    const tbody = document.getElementById('invoicesTableBody');
    if (!tbody) return;
    const paged = paginate(list, 'invoices');

    if (!paged || paged.length === 0) {
        tbody.innerHTML = `<tr><td colspan="9" class="p-8 text-center text-slate-500 font-semibold">لا توجد مستندات مطابقة للبحث</td></tr>`;
    } else {
        tbody.innerHTML = paged.map(i => {
            const typeBadges = {
                'Invoice': 'bg-blue-500/15 text-blue-400 border border-blue-500/30',
                'Quotation': 'bg-amber-500/15 text-amber-400 border border-amber-500/30',
                'SalesOrder': 'bg-indigo-500/15 text-indigo-400 border border-indigo-500/30',
                'CreditNote': 'bg-rose-500/15 text-rose-400 border border-rose-500/30'
            };
            const typeLabels = {
                'Invoice': 'Sales Invoice',
                'Quotation': 'Quote',
                'SalesOrder': 'Sales Order',
                'CreditNote': 'Credit Note (Return)'
            };

            const statusBadges = {
                'Paid': 'bg-emerald-500/10 text-emerald-400 border border-emerald-500/20',
                'Partially Paid': 'bg-cyan-500/10 text-cyan-400 border border-cyan-500/20',
                'Issued': 'bg-blue-500/10 text-blue-400 border border-blue-500/20',
                'Draft': 'bg-slate-700 text-slate-300',
                'Voided/Returned': 'bg-rose-500/10 text-rose-400 border border-rose-500/20'
            };
            const statusLabels = {
                'Paid': 'Paid',
                'Partially Paid': 'Partially Paid',
                'Issued': 'Issued',
                'Draft': 'Draft',
                'Voided/Returned': 'Returned / Voided'
            };

            const dateStr = i.issueDate ? new Date(i.issueDate).toISOString().slice(0, 10) : '-';

            return `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40">
                <td class="p-3 font-mono font-black text-indigo-300">#${i.invoiceID}</td>
                <td class="p-3">
                    <span class="font-mono font-bold text-white block">${i.invoiceNumber}</span>
                    ${i.referenceNumber ? `<span class="text-[10px] text-slate-500 font-mono">Original: ${escapeHtml(i.referenceNumber)}</span>` : ''}
                </td>
                <td class="p-3">
                    <span class="px-2.5 py-1 rounded-full text-[11px] font-bold ${typeBadges[i.documentType] || ''}">${typeLabels[i.documentType] || i.documentType}</span>
                </td>
                <td class="p-3">
                    <div class="text-white font-bold text-xs">${i.customerName}</div>
                    <span class="text-[10px] text-purple-400 font-bold">${i.customerTier || 'Retail'}</span>
                </td>
                <td class="p-3 font-mono text-xs text-slate-400">${dateStr}</td>
                <td class="p-3 font-mono text-xs">${i.paymentTerms}</td>
                <td class="p-3">
                    <span class="font-mono font-bold text-emerald-400 block">${formatCurrency(i.grandTotal, globalSettings.currencySymbol)}</span>
                    ${i.remainingBalance > 0 ? `<span class="text-[10px] font-mono text-amber-400">Remaining: ${formatCurrency(i.remainingBalance, globalSettings.currencySymbol)}</span>` : '<span class="text-[10px] text-emerald-500 font-bold">Paid in full</span>'}
                </td>
                <td class="p-3">
                    <span class="px-2 py-0.5 rounded-full text-[10px] font-bold ${statusBadges[i.status] || ''}">${statusLabels[i.status] || i.status}</span>
                </td>
                <td class="p-3 text-center space-x-1 space-x-reverse whitespace-nowrap">
                    <button type="button" onclick="previewCommercialInvoice(${i.invoiceID})" class="bg-blue-500/10 text-blue-400 hover:bg-blue-500/20 border border-blue-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="Preview and print"><i class="fa-solid fa-print"></i></button>
                    ${i.documentType === 'Quotation' ? `<button type="button" onclick="convertDocument(${i.invoiceID}, 'SalesOrder')" class="bg-indigo-500/10 text-indigo-400 hover:bg-indigo-500/20 border border-indigo-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="Convert to sales order"><i class="fa-solid fa-arrow-turn-right"></i> Sales Order</button>` : ''}
                    ${i.documentType === 'SalesOrder' ? `<button type="button" onclick="convertDocument(${i.invoiceID}, 'Invoice')" class="bg-emerald-500/10 text-emerald-400 hover:bg-emerald-500/20 border border-emerald-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="Convert to invoice"><i class="fa-solid fa-check-double"></i> Invoice</button>` : ''}
                    ${(i.documentType === 'Invoice' && i.remainingBalance > 0) ? `<button type="button" onclick="openPaymentModal(${i.invoiceID}, '${i.invoiceNumber}', ${i.remainingBalance})" class="bg-emerald-500/10 text-emerald-400 hover:bg-emerald-500/20 border border-emerald-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="Record payment"><i class="fa-solid fa-hand-holding-dollar"></i> Payment</button>` : ''}
                    ${(i.documentType === 'Invoice' && i.status !== 'Voided/Returned') ? `<button type="button" onclick="createReturnFromInvoice(${i.invoiceID})" class="bg-rose-500/10 text-rose-400 hover:bg-rose-500/20 border border-rose-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="Create sales return"><i class="fa-solid fa-rotate-left"></i> Return</button>` : ''}
                </td>
            </tr>`;
        }).join('');
    }
    renderPaginationControls('invoicesPagination', list, 'invoices', 'changeInvoicesPage');
}

function changeInvoicesPage(p) {
    pageState.invoices.current = p;
    renderInvoices(globalInvoices);
}

// Open Commercial Document Builder Modal
async function openCommercialInvoiceModal(prefillType = 'Invoice', relatedInvoice = null) {
    try {
        await Promise.all([
            loadCustomersTable(),
            loadProductsTable(),
            loadWarehousesTable(),
            loadProductPricesForInvoice().catch(error => {
                globalProductPrices = [];
                showToast(error.message || 'تعذر تحميل أسعار المصفوفة؛ ستُستخدم أسعار الأصناف الأساسية.', 'error');
            })
        ]);
    } catch (error) {
        showToast(error.message || 'تعذر تحميل بيانات إنشاء المستند.', 'error');
        return;
    }
    
    // Populate customers
    const custSelect = document.getElementById('cinvCustomer');
    custSelect.innerHTML = '<option value="">-- اختر العميل --</option>' + globalCustomers.map(c => `
        <option value="${c.customerID}">${c.customerName} [${c.customerTier || 'Retail'}] (حد ائتماني: ${parseFloat(c.creditLimit || 0).toLocaleString()} ج.م)</option>`).join('');

    // Populate warehouses
    const whSelect = document.getElementById('cinvWarehouse');
    whSelect.innerHTML = globalWarehouses.map(w => `<option value="${w.warehouseID}">${w.warehouseName}</option>`).join('');

    // Populate cost centers
    const ccSelect = document.getElementById('cinvCostCenter');
    ccSelect.innerHTML = '<option value="">-- اختياري --</option>' + globalCostCenters.map(cc => `<option value="${cc.costCenterID}">${cc.code} - ${cc.name}</option>`).join('');

    document.getElementById('cinvDocType').value = prefillType;
    document.getElementById('cinvIssueDate').value = new Date().toISOString().slice(0, 10);
    document.getElementById('cinvDueDate').value = new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 10);
    document.getElementById('cinvPaymentTerms').value = 'Cash';
    document.getElementById('cinvCurrencyCode').value = 'KWD';
    document.getElementById('cinvExchangeRate').value = '1';
    document.getElementById('cinvVatRate').value = '14';
    document.getElementById('cinvDiscountRate').value = '0';
    document.getElementById('cinvPaidAmount').value = '0';
    document.getElementById('cinvNotes').value = '';
    document.getElementById('cinvCreditOverride').checked = false;
    document.getElementById('cinvCreditOverrideBox').classList.add('hidden');
    document.getElementById('cinvCreditWarningBox').classList.add('hidden');

    if (relatedInvoice) {
        document.getElementById('cinvRefNumber').value = relatedInvoice.invoiceNumber;
        document.getElementById('cinvRelatedId').value = relatedInvoice.invoiceID;
        document.getElementById('cinvCustomer').value = relatedInvoice.customerID;
        document.getElementById('cinvCurrencyCode').value = relatedInvoice.currencyCode || 'KWD';
        document.getElementById('cinvExchangeRate').value = String(relatedInvoice.exchangeRate || 1);
        document.getElementById('cinvVatRate').value = String(relatedInvoice.taxRate ?? 14);
        document.getElementById('cinvPaymentTerms').value = relatedInvoice.paymentTerms || 'Cash';
        currentInvoiceLines = (relatedInvoice.items || []).map(it => ({
            productId: it.productID,
            quantity: it.quantity,
            unitPrice: it.unitPrice,
            costPrice: it.costPrice,
            discountRate: it.discountRate || 0,
            discountAmount: it.discountAmount || 0,
            priceTierUsed: it.priceTierUsed || 'Retail',
            taxRate: it.taxRate ?? 14
        }));
    } else {
        document.getElementById('cinvRefNumber').value = '';
        document.getElementById('cinvRelatedId').value = '';
        currentInvoiceLines = [
            { productId: globalProducts[0]?.productID || '', quantity: 1, unitPrice: globalProducts[0]?.unitPrice || 0, costPrice: globalProducts[0]?.costPrice || 0, priceTierUsed: 'Retail', discountRate: 0, discountAmount: 0, taxRate: 14 }
        ];
    }

    invoicePricingCustomerId = Number(document.getElementById('cinvCustomer').value || 0) || null;
    if (!relatedInvoice) currentInvoiceLines.forEach((line, index) => updateInvoiceTierPrice(index));
    renderInvoiceLines();
    checkCustomerCreditLimit();
    document.getElementById('commercialInvoiceModal').classList.remove('hidden');
}

function addInvoiceLine() {
    const firstProd = globalProducts[0] || {};
    currentInvoiceLines.push({
        productId: firstProd.productID || '',
        quantity: 1,
        unitPrice: firstProd.unitPrice || 0,
        costPrice: firstProd.costPrice || 0,
        priceTierUsed: 'Retail',
        discountRate: 0,
        discountAmount: 0,
        taxRate: 14
    });
    renderInvoiceLines();
}

function removeInvoiceLine(idx) {
    if (currentInvoiceLines.length <= 1) {
        showToast("يجب أن تحتوي الفاتورة على بند واحد على الأقل", "error");
        return;
    }
    currentInvoiceLines.splice(idx, 1);
    renderInvoiceLines();
}

function renderInvoiceLines() {
    const tbody = document.getElementById('cinvLinesBody');
    if (!tbody) return;

    tbody.innerHTML = currentInvoiceLines.map((line, idx) => {
        const prod = globalProducts.find(p => p.productID === parseInt(line.productId, 10)) || {};
        const unitPrice = line.unitPrice || prod.unitPrice || 0;
        const costPrice = prod.costPrice || 0;
        const qty = line.quantity || 1;
        const lineGross = qty * unitPrice;
        const lineDiscount = line.discountRate > 0 ? (lineGross * line.discountRate / 100) : (line.discountAmount || 0);
        const lineTaxable = Math.max(0, lineGross - lineDiscount);
        const lineTax = lineTaxable * ((line.taxRate ?? 14) / 100);
        const lineTotal = lineTaxable + lineTax;
        const lineMargin = unitPrice > 0 ? (((unitPrice - costPrice) / unitPrice) * 100).toFixed(1) : 0;
        const stockQty = prod.stockQuantity !== undefined ? prod.stockQuantity : 0;

        return `
        <tr class="border-b border-slate-800/60">
            <td class="p-2 w-8 text-center font-mono text-xs text-slate-500">${idx + 1}</td>
            <td class="p-2">
                <select onchange="updateInvoiceProduct(${idx}, this.value)" class="erp-input w-full rounded-lg p-2 text-xs">
                    ${globalProducts.map(p => `<option value="${p.productID}" ${String(line.productId) === String(p.productID) ? 'selected' : ''}>${p.productName} (متاح: ${p.stockQuantity})</option>`).join('')}
                </select>
                <div class="flex items-center gap-2 mt-1 text-[10px]">
                    <span class="${stockQty < 5 ? 'text-rose-400 font-bold' : 'text-slate-400'}">المخزون المتوفر: ${stockQty} وحدة</span>
                    <span class="text-indigo-400 font-bold">الهامش: ${lineMargin}%</span>
                </div>
            </td>
            <td class="p-2 w-24">
                <select aria-label="فئة سعر البند ${idx + 1}" onchange="updateInvoiceTier(${idx}, this.value)" class="erp-input w-full rounded-lg p-2 text-xs">
                    ${['Retail', 'Wholesale', 'Special', 'Custom'].map(tier => `<option value="${tier}" ${(line.priceTierUsed || 'Retail') === tier ? 'selected' : ''}>${tier}</option>`).join('')}
                </select>
            </td>
            <td class="p-2 w-20">
                <input type="number" min="1" step="1" value="${qty}" oninput="updateInvoiceLine(${idx}, 'quantity', this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-white font-mono font-bold text-center">
            </td>
            <td class="p-2 w-28">
                <input type="number" step="0.01" value="${unitPrice}" oninput="updateInvoiceLine(${idx}, 'unitPrice', this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-white font-mono font-bold">
            </td>
            <td class="p-2 w-20">
                <input type="number" min="0" max="100" step="0.5" value="${line.discountRate || 0}" oninput="updateInvoiceLine(${idx}, 'discountRate', this.value)" placeholder="%" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-amber-400 font-mono text-center">
            </td>
            <td class="p-2 w-20">
                <input type="number" step="0.5" value="${line.taxRate !== undefined ? line.taxRate : 14}" oninput="updateInvoiceLine(${idx}, 'taxRate', this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-slate-300 font-mono text-center">
            </td>
            <td class="p-2 w-28 text-left font-mono font-black text-xs text-emerald-400">
                ${lineTotal.toFixed(2)} ${globalSettings.currencySymbol}
            </td>
            <td class="p-2 w-10 text-center">
                <button type="button" onclick="removeInvoiceLine(${idx})" class="text-rose-400 hover:text-rose-300 text-xs"><i class="fa-solid fa-trash-can"></i></button>
            </td>
        </tr>`;
    }).join('');

    calculateInvoiceTotals();
}

function updateInvoiceProduct(idx, prodId) {
    const prod = globalProducts.find(p => p.productID === parseInt(prodId, 10));
    if (prod) {
        currentInvoiceLines[idx].productId = prod.productID;
        currentInvoiceLines[idx].unitPrice = prod.unitPrice;
        currentInvoiceLines[idx].costPrice = prod.costPrice;
        updateInvoiceTierPrice(idx);
    }
    renderInvoiceLines();
}

async function loadProductPricesForInvoice() {
    const response = await apiFetch(`${API_URL}/ProductPrices`);
    if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر تحميل أسعار المصفوفة للفواتير.'));
    globalProductPrices = await response.json();
}

function updateInvoiceTier(idx, tier) {
    if (!currentInvoiceLines[idx]) return;
    currentInvoiceLines[idx].priceTierUsed = tier;
    updateInvoiceTierPrice(idx);
    renderInvoiceLines();
}

function updateInvoiceTierPrice(idx) {
    const line = currentInvoiceLines[idx];
    if (!line) return;
    const product = globalProducts.find(item => Number(item.productID) === Number(line.productId));
    if (!product) return;
    const tier = line.priceTierUsed || 'Retail';
    const customerId = Number(document.getElementById('cinvCustomer')?.value || 0) || null;
    const warehouseId = Number(document.getElementById('cinvWarehouse')?.value || 0);
    const branchId = Number(globalWarehouses.find(item => Number(item.warehouseID) === warehouseId)?.branchID || currentBranchId || 0) || null;
    const currencyCode = document.getElementById('cinvCurrencyCode')?.value || 'KWD';
    const targetRate = Number(document.getElementById('cinvExchangeRate')?.value || 1);
    const sourceRates = { KWD: 1, SAR: 0.082, EGP: 0.0062, USD: 0.307 };
    const matching = globalProductPrices
        .filter(price => Number(price.productID) === Number(product.productID) &&
            String(price.priceTier).toLowerCase() === tier.toLowerCase() &&
            price.isActive !== false &&
            (price.customerID == null || Number(price.customerID) === customerId) &&
            (price.branchID == null || Number(price.branchID) === branchId))
        .sort((left, right) =>
            (Number(right.customerID != null) * 2 + Number(right.branchID != null)) -
            (Number(left.customerID != null) * 2 + Number(left.branchID != null)));
    if (tier === 'Custom') return;
    if (matching.length) {
        const sourceRate = sourceRates[String(matching[0].currencyCode || 'KWD').toUpperCase()];
        const effectiveRate = Number.isFinite(targetRate) && targetRate > 0 ? targetRate : 1;
        if (sourceRate) line.unitPrice = Math.round((Number(matching[0].unitPrice) * sourceRate / effectiveRate) * 1000) / 1000;
        return;
    }
    line.unitPrice = Number(tier === 'Wholesale'
        ? product.wholesalePrice ?? product.retailPrice ?? product.unitPrice
        : tier === 'Special'
            ? product.specialPrice ?? product.retailPrice ?? product.unitPrice
            : product.retailPrice ?? product.unitPrice) || 0;
}

function onInvoiceCurrencyChange() {
    const currency = document.getElementById('cinvCurrencyCode')?.value || 'KWD';
    const defaultRates = { KWD: 1, SAR: 0.082, EGP: 0.0062, USD: 0.307 };
    const rateInput = document.getElementById('cinvExchangeRate');
    if (rateInput) rateInput.value = String(defaultRates[currency] || 1);
    currentInvoiceLines.forEach((_, index) => updateInvoiceTierPrice(index));
    renderInvoiceLines();
}

function onInvoiceExchangeRateChange() {
    currentInvoiceLines.forEach((_, index) => updateInvoiceTierPrice(index));
    renderInvoiceLines();
}

function applyHeaderVatRate(value) {
    const rate = Number(value);
    if (!Number.isFinite(rate) || rate < 0 || rate > 100) {
        showToast('نسبة الضريبة يجب أن تكون من 0 إلى 100.', 'error');
        return;
    }
    currentInvoiceLines.forEach(line => { line.taxRate = rate; });
    renderInvoiceLines();
}

function updateInvoiceLine(idx, field, value) {
    currentInvoiceLines[idx][field] = parseFloat(value) || 0;
    renderInvoiceLines();
}

function calculateInvoiceTotals() {
    let subtotal = 0;
    let totalTax = 0;
    let lineDiscounts = 0;

    currentInvoiceLines.forEach(l => {
        const prod = globalProducts.find(p => p.productID === parseInt(l.productId, 10)) || {};
        const price = l.unitPrice || prod.unitPrice || 0;
        const qty = l.quantity || 1;
        const gross = qty * price;
        const disc = l.discountRate > 0 ? (gross * l.discountRate / 100) : (l.discountAmount || 0);
        const taxable = Math.max(0, gross - disc);
        const tax = taxable * ((l.taxRate ?? 14) / 100);

        subtotal += gross;
        lineDiscounts += disc;
        totalTax += tax;
    });

    const docDiscountRate = parseFloat(document.getElementById('cinvDiscountRate')?.value || 0);
    const invoiceDiscount = docDiscountRate > 0 ? ((subtotal - lineDiscounts) * docDiscountRate / 100) : 0;
    const totalDiscount = lineDiscounts + invoiceDiscount;
    const grandTotal = Math.max(0, subtotal - totalDiscount + totalTax);

    const terms = document.getElementById('cinvPaymentTerms')?.value || 'Cash';
    let paid = parseFloat(document.getElementById('cinvPaidAmount')?.value || 0);
    if (terms === 'Cash') {
        paid = grandTotal;
        document.getElementById('cinvPaidAmount').value = grandTotal.toFixed(2);
    }
    const remaining = Math.max(0, grandTotal - paid);

    const currencyCode = document.getElementById('cinvCurrencyCode')?.value || 'KWD';
    const currencySymbols = { KWD: 'د.ك', SAR: 'ر.س', EGP: 'ج.م', USD: '$' };
    const currencySymbol = currencySymbols[currencyCode] || currencyCode;
    document.getElementById('cinvSubtotal').innerText = formatCurrency(subtotal, currencySymbol);
    document.getElementById('cinvTotalDiscount').innerText = formatCurrency(totalDiscount, currencySymbol);
    document.getElementById('cinvTotalTax').innerText = formatCurrency(totalTax, currencySymbol);
    document.getElementById('cinvGrandTotal').innerText = formatCurrency(grandTotal, currencySymbol);
    document.getElementById('cinvRemaining').innerText = formatCurrency(remaining, currencySymbol);
    const exchangeRate = Number(document.getElementById('cinvExchangeRate')?.value || 1);
    const baseTotal = exchangeRate > 0 ? grandTotal * exchangeRate : 0;
    const costTotal = currentInvoiceLines.reduce((sum, line) => {
        const product = globalProducts.find(item => Number(item.productID) === Number(line.productId));
        return sum + (Number(product?.costPrice) || 0) * (Number(line.quantity) || 0) * exchangeRate;
    }, 0);
    const baseTotalElement = document.getElementById('cinvBaseTotalKwd');
    const profitElement = document.getElementById('cinvTotalProfitKwd');
    if (baseTotalElement) baseTotalElement.innerText = formatCurrency(baseTotal, 'KWD');
    if (profitElement) profitElement.innerText = formatCurrency(baseTotal - costTotal, 'KWD');

    checkCustomerCreditLimit(remaining);
}

async function checkCustomerCreditLimit(additionalAmount = 0) {
    const custId = parseInt(document.getElementById('cinvCustomer')?.value, 10);
    if ((Number.isFinite(custId) ? custId : null) !== invoicePricingCustomerId) {
        invoicePricingCustomerId = Number.isFinite(custId) ? custId : null;
        currentInvoiceLines.forEach((_, index) => updateInvoiceTierPrice(index));
        if (currentInvoiceLines.length) renderInvoiceLines();
    }
    if (!custId) {
        document.getElementById('cinvCreditBadge').innerText = 'اختر العميل لمعاينة رصيده الائتماني';
        document.getElementById('cinvCreditWarningBox').classList.add('hidden');
        return;
    }

    try {
        const res = await apiFetch(`${API_URL}/Customers/${custId}/CreditStatus`);
        if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر التحقق من رصيد العميل الائتماني.'));
        const cs = await res.json();

        const badge = document.getElementById('cinvCreditBadge');
        badge.innerHTML = `تصنيف: <span class="text-purple-300 font-bold">${cs.customerTier}</span> | الحد: <span class="text-white font-mono font-bold">${cs.creditLimit.toLocaleString()} ج.م</span> | المفتوح: <span class="text-amber-400 font-mono font-bold">${cs.currentOpenBalance.toLocaleString()} ج.م</span> | المتاح: <span class="text-emerald-400 font-mono font-bold">${cs.availableCredit.toLocaleString()} ج.م</span>`;

        const projected = cs.currentOpenBalance + additionalAmount;
        const warningBox = document.getElementById('cinvCreditWarningBox');
        const overrideBox = document.getElementById('cinvCreditOverrideBox');

        if (cs.creditLimit > 0 && projected > cs.creditLimit && document.getElementById('cinvPaymentTerms')?.value !== 'Cash') {
            warningBox.classList.remove('hidden');
            warningBox.innerHTML = `<i class="fa-solid fa-triangle-exclamation text-amber-400"></i> تنبيه ائتماني: سيتجاوز العميل حده الائتماني بمقدار ${(projected - cs.creditLimit).toLocaleString()} ج.م! (الرصيد المتوقع: ${projected.toLocaleString()} ج.م)`;
            overrideBox.classList.remove('hidden');
        } else {
            warningBox.classList.add('hidden');
            overrideBox.classList.add('hidden');
        }
    } catch (e) {
        showToast(e.message || 'تعذر التحقق من رصيد العميل الائتماني.', 'error');
    }
}

async function handleCommercialInvoiceSubmit(e) {
    e.preventDefault();
    const custId = parseInt(document.getElementById('cinvCustomer').value, 10);
    const whId = parseInt(document.getElementById('cinvWarehouse').value, 10);
    const ccVal = document.getElementById('cinvCostCenter').value;
    const relVal = document.getElementById('cinvRelatedId').value;
    const exchangeRate = Number(document.getElementById('cinvExchangeRate').value);
    if (!Number.isInteger(custId) || custId <= 0 || !Number.isInteger(whId) || whId <= 0) {
        showToast('اختر العميل والمستودع قبل حفظ المستند.', 'error');
        return;
    }
    if (!Number.isFinite(exchangeRate) || exchangeRate <= 0) {
        showToast('سعر الصرف يجب أن يكون رقماً أكبر من صفر.', 'error');
        return;
    }
    if (!currentInvoiceLines.length || currentInvoiceLines.some(line =>
        !Number.isInteger(Number(line.productId)) ||
        !Number.isInteger(Number(line.quantity)) || Number(line.quantity) <= 0 ||
        !Number.isFinite(Number(line.unitPrice)) || Number(line.unitPrice) < 0)) {
        showToast('تحقق من اختيار منتج صالح وإدخال كمية صحيحة وسعر غير سالب لكل بند.', 'error');
        return;
    }

    const payload = {
        documentType: document.getElementById('cinvDocType').value,
        referenceNumber: document.getElementById('cinvRefNumber').value.trim() || null,
        relatedInvoiceID: relVal ? parseInt(relVal, 10) : null,
        customerID: custId,
        warehouseID: whId,
        branchID: globalWarehouses.find(warehouse => Number(warehouse.warehouseID) === whId)?.branchID || currentBranchId || null,
        costCenterID: ccVal ? parseInt(ccVal, 10) : null,
        salesmanId: parseInt(document.getElementById('cinvSalesmanId').value, 10) || null,
        currencyCode: document.getElementById('cinvCurrencyCode').value,
        exchangeRate,
        taxRate: parseFloat(document.getElementById('cinvVatRate').value),
        issueDate: document.getElementById('cinvIssueDate').value,
        dueDate: document.getElementById('cinvDueDate').value,
        paymentTerms: document.getElementById('cinvPaymentTerms').value,
        invoiceDiscountRate: parseFloat(document.getElementById('cinvDiscountRate').value) || 0,
        paidAmount: parseFloat(document.getElementById('cinvPaidAmount').value) || 0,
        allowCreditOverride: document.getElementById('cinvCreditOverride').checked,
        notes: document.getElementById('cinvNotes').value.trim() || null,
        createdBy: currentUserRole,
        items: currentInvoiceLines.map(l => ({
            productID: parseInt(l.productId, 10),
            quantity: parseFloat(l.quantity) || 1,
            unitPrice: parseFloat(l.unitPrice) || 0,
            priceTierUsed: l.priceTierUsed || 'Retail',
            discountRate: parseFloat(l.discountRate) || 0,
            taxRate: parseFloat(l.taxRate !== undefined ? l.taxRate : 14)
        }))
    };

    const submitButton = e.submitter || e.currentTarget.querySelector('button[type="submit"]');
    if (submitButton) submitButton.disabled = true;
    try {
        const res = await apiFetch(`${API_URL}/Invoices`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });

        if (res.ok) {
            closeModal('commercialInvoiceModal');
            showToast("تم إصدار المستند التجاري وترحيله بنجاح", "success");
            await loadInvoicesTable();
            await loadDashboardData();
        } else {
            showToast(await getApiErrorMessage(res, 'فشل إصدار المستند التجاري.'), 'error');
        }
    } catch (error) {
        showToast(error.message || 'خطأ أثناء إصدار المستند.', 'error');
    } finally {
        if (submitButton) submitButton.disabled = false;
    }
}

async function convertDocument(id, targetType) {
    if (!confirm(`هل أنت متأكد من تحويل المستند رقم #${id} إلى ${targetType === 'SalesOrder' ? 'أمر بيع معتمد' : 'فاتورة مبيعات رسمية'}؟`)) return;
    try {
        const res = await apiFetch(`${API_URL}/Invoices/${id}/Convert?targetType=${targetType}`, { method: 'POST' });
        if (res.ok) {
            showToast(`تم تحويل المستند بنجاح إلى ${targetType}`, "success");
            await loadInvoicesTable();
            await loadDashboardData();
        } else {
            showToast(await getApiErrorMessage(res, 'تعذر تحويل المستند.'), 'error');
        }
    } catch (error) {
        showToast(error.message || 'خطأ أثناء تحويل المستند.', 'error');
    }
}

function openPaymentModal(invoiceId, invoiceNumber, remainingBalance) {
    document.getElementById('payInvoiceId').value = invoiceId;
    document.getElementById('payInvoiceNumber').innerText = invoiceNumber;
    document.getElementById('payRemainingBalance').innerText = `${remainingBalance.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('payAmount').value = remainingBalance.toFixed(2);
    document.getElementById('payAmount').max = remainingBalance;
    document.getElementById('payMethod').value = 'Cash';
    document.getElementById('payNotes').value = '';
    document.getElementById('recordPaymentModal').classList.remove('hidden');
}

async function handlePaymentSubmit(e) {
    e.preventDefault();
    const id = document.getElementById('payInvoiceId').value;
    const amount = Number(document.getElementById('payAmount').value);
    const maxAmount = Number(document.getElementById('payAmount').max);
    if (!Number.isFinite(amount) || amount <= 0 || (Number.isFinite(maxAmount) && maxAmount > 0 && amount > maxAmount)) {
        showToast('أدخل مبلغ سداد أكبر من صفر ولا يتجاوز الرصيد المستحق.', 'error');
        return;
    }
    const payload = {
        amount,
        paymentMethod: document.getElementById('payMethod').value,
        receivedBy: currentUserRole,
        notes: document.getElementById('payNotes').value.trim() || null
    };

    try {
        const res = await apiFetch(`${API_URL}/Invoices/${id}/Payment`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });

        if (res.ok) {
            closeModal('recordPaymentModal');
            showToast("تم تسجيل السداد وترحيل سند القبض بنجاح", "success");
            await loadInvoicesTable();
            await loadFinanceData();
        } else {
            showToast(await getApiErrorMessage(res, 'تعذر تسجيل السداد.'), 'error');
        }
    } catch (error) {
        showToast(error.message || 'خطأ أثناء تسجيل السداد.', 'error');
    }
}

async function createReturnFromInvoice(id) {
    try {
        const res = await apiFetch(`${API_URL}/Invoices/${id}`);
        if (!res.ok) throw new Error();
        const inv = await res.json();
        openCommercialInvoiceModal('CreditNote', inv);
    } catch (e) {
        showToast("تعذر استرجاع بيانات الفاتورة الأصلية لعمل المرتجع", "error");
    }
}

// Print & Thermal Preview Engine
async function previewCommercialInvoice(id) {
    try {
        const res = await apiFetch(`${API_URL}/Invoices/${id}`);
        if (!res.ok) throw new Error();
        const inv = await res.json();
        currentActivePrintData = inv;
        renderPrintPreview();
        document.getElementById('invoicePrintModal').classList.remove('hidden');
    } catch (e) {
        showToast("Could not load the invoice for printing.", "error");
    }
}

function setPrintFormat(mode) {
    printFormatMode = mode;
    document.getElementById('btnPrintA4').className = mode === 'A4' ? 'px-3 py-1.5 rounded-xl text-xs font-bold bg-indigo-600 text-white' : 'px-3 py-1.5 rounded-xl text-xs font-bold bg-slate-200 text-slate-700';
    document.getElementById('btnPrintThermal').className = mode === 'thermal' ? 'px-3 py-1.5 rounded-xl text-xs font-bold bg-indigo-600 text-white' : 'px-3 py-1.5 rounded-xl text-xs font-bold bg-slate-200 text-slate-700';
    renderPrintPreview();
}

function renderPrintPreview() {
    if (!currentActivePrintData) return;
    const inv = currentActivePrintData;
    const container = document.getElementById('printableInvoiceContent');
    const docLabels = {
        'Invoice': 'فاتورة مبيعات ضريبية',
        'Quotation': 'عرض أسعار تجاري',
        'SalesOrder': 'أمر بيع وتجهيز',
        'CreditNote': 'إشعار دائن (مرتجع مبيعات)'
    };

    if (printFormatMode === 'thermal') {
        container.className = "thermal-mode bg-white text-slate-900 mx-auto p-4 border border-slate-300 font-mono text-xs";
        container.style.maxWidth = "80mm";
        container.innerHTML = `
            <div class="text-center pb-3 border-b border-dashed border-slate-400">
                <h2 class="text-sm font-black">${globalSettings.companyName}</h2>
                <p class="text-[10px] text-slate-600">الرقم الضريبي: ${globalSettings.taxNumber}</p>
                <p class="text-[10px] text-slate-600">هاتف: ${globalSettings.phone}</p>
                <div class="mt-2 py-1 px-2 border border-black font-bold uppercase">${docLabels[inv.documentType] || inv.documentType}</div>
                <p class="text-xs font-black mt-1">${inv.invoiceNumber}</p>
                <p class="text-[10px]">${inv.issueDate ? new Date(inv.issueDate).toLocaleString('en-US') : '-'}</p>
            </div>
            <div class="py-2 text-[10px] border-b border-dashed border-slate-400">
                <p>العميل: <span class="font-bold">${inv.customer?.customerName || 'عميل نقدي'}</span></p>
                <p>الضريبي للعميل: ${inv.customer?.taxNumber || '-'}</p>
                <p>شروط الدفع: ${inv.paymentTerms}</p>
            </div>
            <table class="w-full my-2 text-right text-[10px] border-collapse">
                <thead>
                    <tr class="border-b border-slate-300">
                        <th class="py-1">البند</th>
                        <th class="py-1 text-center">الكمية</th>
                        <th class="py-1 text-left">الإجمالي</th>
                    </tr>
                </thead>
                <tbody class="divide-y divide-slate-200">
                    ${(inv.items || []).map(it => `
                        <tr>
                            <td class="py-1 leading-tight">${it.product?.productName || it.description}</td>
                            <td class="py-1 text-center font-bold">${it.quantity}</td>
                            <td class="py-1 text-left font-bold">${it.lineTotal.toFixed(2)}</td>
                        </tr>`).join('')}
                </tbody>
            </table>
            <div class="pt-2 border-t border-dashed border-slate-400 space-y-1 text-[11px] font-bold">
                <div class="flex justify-between"><span>المجموع الفرعي:</span><span>${inv.subTotal.toFixed(2)} ج.م</span></div>
                ${inv.totalDiscount > 0 ? `<div class="flex justify-between text-rose-600"><span>الخصم:</span><span>-${inv.totalDiscount.toFixed(2)} ج.م</span></div>` : ''}
                <div class="flex justify-between"><span>ضريبة القيمة المضافة:</span><span>${inv.totalTax.toFixed(2)} ج.م</span></div>
                <div class="flex justify-between text-sm font-black border-t-2 border-black pt-1"><span>الإجمالي النهائي:</span><span>${inv.grandTotal.toFixed(2)} ج.م</span></div>
                <div class="flex justify-between text-[10px]"><span>المدفوع:</span><span>${inv.paidAmount.toFixed(2)} ج.م</span></div>
                <div class="flex justify-between text-[10px]"><span>المتبقي:</span><span>${inv.remainingBalance.toFixed(2)} ج.م</span></div>
            </div>
            <div class="mt-4 pt-3 border-t border-dashed border-slate-400 text-center text-[9px] text-slate-500">
                <i class="fa-solid fa-qrcode text-3xl text-slate-800 block mb-1"></i>
                <p>شكراً لتعاملكم معنا!</p>
                <p>نظام Enterprise ERP المعتمد</p>
            </div>`;
    } else {
        container.className = "bg-white text-slate-900 p-8 rounded-2xl w-full border border-slate-200";
        container.style.maxWidth = "100%";
        container.innerHTML = `
            <div class="flex justify-between items-start pb-6 border-b-2 border-slate-900">
                <div class="flex items-center gap-4">
                    <img src="${globalSettings.companyLogoUrl}" alt="Logo" class="w-16 h-16 rounded-xl object-contain border border-slate-200 p-1">
                    <div>
                        <h2 class="text-xl font-black text-slate-900">${globalSettings.companyName}</h2>
                        <p class="text-xs text-slate-600 font-mono mt-0.5">الرقم الضريبي: ${globalSettings.taxNumber}</p>
                        <p class="text-xs text-slate-600 font-mono">سجل تجاري: ${globalSettings.commercialRegister}</p>
                    </div>
                </div>
                <div class="text-left font-mono">
                    <span class="bg-slate-900 text-white text-xs px-3 py-1 rounded font-bold uppercase tracking-wider">${docLabels[inv.documentType] || inv.documentType}</span>
                    <h3 class="text-base font-black text-slate-900 mt-2">${inv.invoiceNumber}</h3>
                    <p class="text-xs text-slate-500">تاريخ الإصدار: ${inv.issueDate ? new Date(inv.issueDate).toISOString().slice(0, 10) : '-'}</p>
                    <p class="text-xs text-slate-500">تاريخ الاستحقاق: ${inv.dueDate ? new Date(inv.dueDate).toISOString().slice(0, 10) : '-'}</p>
                </div>
            </div>
            <div class="grid grid-cols-2 gap-6 my-6 p-4 rounded-xl bg-slate-50 border border-slate-200 text-xs">
                <div>
                    <span class="font-bold text-slate-500 uppercase tracking-wider block mb-1">بيانات العميل:</span>
                    <h4 class="font-black text-slate-900 text-sm">${inv.customer?.customerName || 'عميل نقدي'}</h4>
                    <p class="text-slate-600 mt-0.5">الهاتف: ${inv.customer?.phone || '-'}</p>
                    <p class="text-slate-600 font-mono">الرقم الضريبي: ${inv.customer?.taxNumber || '-'}</p>
                    <p class="text-slate-600">التصنيف: ${inv.customer?.customerTier || 'Retail'}</p>
                </div>
                <div class="text-left">
                    <span class="font-bold text-slate-500 uppercase tracking-wider block mb-1">بيانات المنشأة والمستودع:</span>
                    <p class="text-slate-700">${globalSettings.address}</p>
                    <p class="text-slate-700 font-mono">هاتف: ${globalSettings.phone}</p>
                    <p class="text-slate-700">المستودع: ${inv.warehouse?.warehouseName || 'المستودع الرئيسي'}</p>
                    ${inv.costCenter ? `<p class="text-slate-700">مركز التكلفة: ${inv.costCenter.name}</p>` : ''}
                </div>
            </div>
            <table class="w-full text-right border-collapse text-xs my-6">
                <thead>
                    <tr class="bg-slate-100 border-y border-slate-300 text-slate-700 font-bold">
                        <th class="p-3">#</th>
                        <th class="p-3">الوصف / الصنف</th>
                        <th class="p-3">الكمية</th>
                        <th class="p-3">سعر الوحدة</th>
                        <th class="p-3">الخصم</th>
                        <th class="p-3">الضريبة (14%)</th>
                        <th class="p-3 text-left">الإجمالي الصافي</th>
                    </tr>
                </thead>
                <tbody class="divide-y divide-slate-200">
                    ${(inv.items || []).map((it, idx) => `
                        <tr>
                            <td class="p-3 text-slate-500 font-mono">${idx + 1}</td>
                            <td class="p-3 font-bold text-slate-800">${it.product?.productName || it.description}</td>
                            <td class="p-3 font-mono font-bold">${it.quantity}</td>
                            <td class="p-3 font-mono">${it.unitPrice.toFixed(2)} ${globalSettings.currencySymbol}</td>
                            <td class="p-3 font-mono text-rose-600">${it.discountAmount > 0 ? it.discountAmount.toFixed(2) : '-'}</td>
                            <td class="p-3 font-mono">${it.taxAmount.toFixed(2)}</td>
                            <td class="p-3 text-left font-mono font-bold">${it.lineTotal.toFixed(2)} ${globalSettings.currencySymbol}</td>
                        </tr>`).join('')}
                </tbody>
            </table>
            <div class="flex justify-between items-end pt-6 border-t-2 border-slate-900 mt-6">
                <div class="flex items-center gap-3">
                    <div class="w-20 h-20 border border-slate-300 rounded-lg p-1.5 flex flex-col items-center justify-center text-center">
                        <i class="fa-solid fa-qrcode text-3xl text-slate-800"></i>
                        <span class="text-[8px] text-slate-500 mt-1 font-mono">فاتورة مشفرة ZATCA/ETA</span>
                    </div>
                    <div class="text-[10px] text-slate-500 leading-tight">
                        <p class="font-bold text-slate-800">فاتورة إلكترونية معتمدة مطابقة للمعايير الضريبية.</p>
                        <p>شروط السداد: ${inv.paymentTerms}</p>
                    </div>
                </div>
                <div class="w-72 space-y-1.5 text-xs text-left font-mono">
                    <div class="flex justify-between text-slate-600"><span>المجموع الفرعي:</span><span>${inv.subTotal.toFixed(2)} ${globalSettings.currencySymbol}</span></div>
                    ${inv.totalDiscount > 0 ? `<div class="flex justify-between text-rose-600"><span>إجمالي الخصم:</span><span>-${inv.totalDiscount.toFixed(2)} ${globalSettings.currencySymbol}</span></div>` : ''}
                    <div class="flex justify-between text-slate-600"><span>ضريبة القيمة المضافة:</span><span>${inv.totalTax.toFixed(2)} ${globalSettings.currencySymbol}</span></div>
                    <div class="flex justify-between font-black text-sm text-slate-900 pt-2 border-t border-slate-300"><span>الإجمالي الكلي:</span><span>${inv.grandTotal.toFixed(2)} ${globalSettings.currencySymbol}</span></div>
                    <div class="flex justify-between text-emerald-600 font-bold"><span>المبلغ المسدد:</span><span>${inv.paidAmount.toFixed(2)} ${globalSettings.currencySymbol}</span></div>
                    <div class="flex justify-between text-amber-600 font-bold"><span>الرصيد المتبقي:</span><span>${inv.remainingBalance.toFixed(2)} ${globalSettings.currencySymbol}</span></div>
                </div>
            </div>
            <div class="grid grid-cols-2 gap-12 mt-10 pt-6 border-t border-dashed border-slate-300 text-center text-xs text-slate-600">
                <div><p class="font-bold text-slate-800">توقيع المستلم / العميل</p><p class="mt-6">......................................</p></div>
                <div><p class="font-bold text-slate-800">توقيع وختم الإدارة المالية</p><p class="mt-6">......................................</p></div>
            </div>`;
    }
}

function exportCurrentInvoiceToJSON() {
    if (!currentActivePrintData) return;
    const dataStr = "data:text/json;charset=utf-8," + encodeURIComponent(JSON.stringify(currentActivePrintData, null, 2));
    const a = document.createElement('a');
    a.href = dataStr;
    a.download = `${currentActivePrintData.invoiceNumber || 'invoice'}.json`;
    a.click();
}

// =========================================================================
// 5. CUSTOMER CREDIT MODAL & PRODUCTS / WAREHOUSES / PARTNERS / HR / AUDIT
// =========================================================================
async function openCustomerCreditModal(custId) {
    try {
        const res = await apiFetch(`${API_URL}/Customers/${custId}/CreditStatus`);
        if (!res.ok) throw new Error();
        const cs = await res.json();

        document.getElementById('ccmName').innerText = cs.customerName;
        document.getElementById('ccmTier').innerText = cs.customerTier;
        document.getElementById('ccmLimit').innerText = `${cs.creditLimit.toLocaleString()} ${globalSettings.currencySymbol}`;
        document.getElementById('ccmOpenBalance').innerText = `${cs.currentOpenBalance.toLocaleString()} ${globalSettings.currencySymbol}`;
        document.getElementById('ccmAvailable').innerText = `${cs.availableCredit.toLocaleString()} ${globalSettings.currencySymbol}`;
        document.getElementById('ccmInvoicesCount').innerText = cs.openInvoicesCount;

        const pbar = document.getElementById('ccmProgressBar');
        const ptext = document.getElementById('ccmProgressText');
        const pct = Math.min(100, Math.max(0, cs.creditUsagePercent));
        pbar.style.width = `${pct}%`;
        ptext.innerText = `${cs.creditUsagePercent}% of the credit limit used`;

        if (cs.creditUsagePercent >= 100) {
            pbar.className = 'bg-rose-500 h-2.5 rounded-full';
        } else if (cs.creditUsagePercent >= 80) {
            pbar.className = 'bg-amber-500 h-2.5 rounded-full';
        } else {
            pbar.className = 'bg-emerald-500 h-2.5 rounded-full';
        }

        document.getElementById('customerCreditModal').classList.remove('hidden');
    } catch (e) {
        showToast("Could not load the customer credit status.", "error");
    }
}

// 6. Products
async function loadProductsTable() {
    try {
        const res = await apiFetch(`${API_URL}/Products`);
        if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل المنتجات.'));
        globalProducts = await res.json();
        renderProducts(globalProducts);
    } catch (error) {
        console.error(error);
        showToast(error.message || 'تعذر تحميل المنتجات.', 'error');
    }
}

function renderProducts(list) {
    const tbody = document.getElementById('productsTableBody');
    if (!tbody) return;
    const paged = paginate(list, 'products');

    if (!paged || paged.length === 0) {
        tbody.innerHTML = `<tr><td colspan="9" class="p-8 text-center text-slate-500 font-semibold">لا توجد منتجات مسجلة</td></tr>`;
    } else {
        const canEdit = currentUserRole === 'Admin' || currentUserRole === 'Warehouse';
        const canDelete = currentUserRole === 'Admin';
        const canViewMargins = currentUserRole === 'Admin' || currentUserRole === 'Accountant';
        tbody.innerHTML = paged.map(p => {
            const pid = p.productID;
            const stock = p.stockQuantity || 0;
            const reorder = p.reorderLevel || 10;
            const isLow = stock <= reorder;
            const stockBadge = isLow
                ? `<span class="bg-rose-500/15 text-rose-400 border border-rose-500/30 px-2.5 py-0.5 rounded-full text-xs font-bold font-mono"><i class="fa-solid fa-triangle-exclamation mr-1"></i> ${stock} (منخفض)</span>`
                : `<span class="bg-emerald-500/15 text-emerald-400 border border-emerald-500/30 px-2.5 py-0.5 rounded-full text-xs font-bold font-mono">${stock} متوفر</span>`;

            return `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40">
                <td class="p-4 font-mono font-bold text-slate-400">#${pid}</td>
                <td class="p-4 font-mono text-indigo-400 font-bold">${escapeHtml(p.sku)}</td>
                <td class="p-4 text-white font-bold">${escapeHtml(p.productName)}</td>
                <td class="p-4 text-emerald-700 font-mono font-bold" dir="ltr">${formatCurrency(p.retailPrice ?? p.unitPrice)}</td>
                <td class="p-4 text-slate-700 font-mono" dir="ltr">${formatCurrency(p.wholesalePrice ?? p.specialPrice ?? p.unitPrice)}</td>
                <td class="p-4 text-slate-600 font-mono" dir="ltr">${formatCurrency(p.minAllowedPrice || 0)}</td>
                <td data-margin-only="true" style="${canViewMargins ? '' : 'display:none'}" class="p-4 text-slate-600 font-mono" dir="ltr">${formatCurrency(p.costPrice)}</td>
                <td class="p-4">${stockBadge}</td>
                <td class="p-4 text-center space-x-1.5 space-x-reverse">
                    ${canEdit ? `<button type="button" onclick="editProduct(${pid})" class="bg-amber-500/10 text-amber-700 hover:bg-amber-500/20 border border-amber-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">تعديل</button>` : '<span class="text-slate-400">قراءة فقط</span>'}
                    ${canDelete ? `<button type="button" onclick="deleteProduct(${pid})" class="bg-rose-500/10 text-rose-700 hover:bg-rose-500/20 border border-rose-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">حذف</button>` : ''}
                </td>
            </tr>`;
        }).join('');
    }
    renderPaginationControls('productsPagination', list, 'products', 'changeProductsPage');
}

function changeProductsPage(p) { pageState.products.current = p; renderProducts(globalProducts); }

function openProductModal() {
    if (currentUserRole !== 'Admin' && currentUserRole !== 'Warehouse') {
        showToast('إدارة المنتجات متاحة لمدير النظام وأمين المستودع.', 'error');
        return;
    }
    document.getElementById('productModalTitle').innerHTML = '<i class="fa-solid fa-box text-amber-400"></i> إضافة منتج جديد';
    document.getElementById('pId').value = '';
    document.getElementById('pSku').value = '';
    document.getElementById('pName').value = '';
    document.getElementById('pPrice').value = '';
    document.getElementById('pCostPrice').value = '';
    document.getElementById('pStock').value = '10';
    document.getElementById('pReorder').value = '5';
    document.getElementById('productModal').classList.remove('hidden');
}

function editProduct(id) {
    if (currentUserRole !== 'Admin' && currentUserRole !== 'Warehouse') {
        showToast('إدارة المنتجات متاحة لمدير النظام وأمين المستودع.', 'error');
        return;
    }
    const p = globalProducts.find(x => x.productID === id);
    if (!p) return;
    document.getElementById('productModalTitle').innerHTML = `<i class="fa-solid fa-box-open text-amber-400"></i> تعديل المنتج #${id}`;
    document.getElementById('pId').value = id;
    document.getElementById('pSku').value = p.sku;
    document.getElementById('pName').value = p.productName;
    document.getElementById('pPrice').value = p.unitPrice;
    document.getElementById('pCostPrice').value = p.costPrice;
    document.getElementById('pStock').value = p.stockQuantity;
    document.getElementById('pReorder').value = p.reorderLevel;
    document.getElementById('productModal').classList.remove('hidden');
}

async function handleProductSubmit(e) {
    e.preventDefault();
    if (currentUserRole !== 'Admin' && currentUserRole !== 'Warehouse') {
        showToast('إدارة المنتجات متاحة لمدير النظام وأمين المستودع.', 'error');
        return;
    }
    const idVal = document.getElementById('pId').value;
    const payload = {
        sku: document.getElementById('pSku').value.trim(),
        productName: document.getElementById('pName').value.trim(),
        unitPrice: parseFloat(document.getElementById('pPrice').value) || 0,
        costPrice: parseFloat(document.getElementById('pCostPrice').value) || 0,
        stockQuantity: parseInt(document.getElementById('pStock').value, 10) || 0,
        reorderLevel: parseInt(document.getElementById('pReorder').value, 10) || 10
    };

    let url = `${API_URL}/Products`;
    let method = 'POST';
    if (idVal && idVal !== "0") {
        payload.productID = parseInt(idVal, 10);
        url = `${API_URL}/Products/${payload.productID}`;
        method = 'PUT';
    }

    try {
        const res = await apiFetch(url, {
            method,
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        if (res.ok || res.status === 204) {
            closeModal('productModal');
            showToast("تم حفظ المنتج بنجاح", "success");
            await loadProductsTable();
        } else {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "تعذر حفظ المنتج", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء حفظ المنتج", "error");
    }
}

async function deleteProduct(id) {
    if (currentUserRole !== 'Admin') {
        showToast('حذف المنتجات متاح لمدير النظام فقط.', 'error');
        return;
    }
    if (!confirm(`هل أنت متأكد من حذف المنتج #${id}؟`)) return;
    try {
        const res = await apiFetch(`${API_URL}/Products/${id}`, { method: 'DELETE' });
        if (res.ok || res.status === 204) {
            showToast("تم حذف المنتج بنجاح", "success");
            await loadProductsTable();
        } else {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "تعذر حذف المنتج", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء حذف المنتج", "error");
    }
}

// 7. Customers
async function loadCustomersTable() {
    try {
        const res = await apiFetch(`${API_URL}/Customers`);
        if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل العملاء.'));
        globalCustomers = await res.json();
        renderCustomers(globalCustomers);
    } catch (error) {
        console.error(error);
        showToast(error.message || 'تعذر تحميل العملاء.', 'error');
    }
}

function renderCustomers(list) {
    const tbody = document.getElementById('customersTableBody');
    if (!tbody) return;
    const paged = paginate(list, 'customers');

    if (!paged || paged.length === 0) {
        tbody.innerHTML = `<tr><td colspan="8" class="p-8 text-center text-slate-500 font-semibold">لا يوجد عملاء مسجلين</td></tr>`;
    } else {
        const canEdit = ['Admin', 'Accountant', 'Sales'].includes(currentUserRole);
        const canDelete = currentUserRole === 'Admin';
        tbody.innerHTML = paged.map(c => `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40">
                <td class="p-4 font-bold text-slate-400 font-mono">#${c.customerID}</td>
                <td class="p-4 text-white font-bold">${c.customerName}</td>
                <td class="p-4"><span class="px-2 py-0.5 rounded text-[10px] font-bold bg-purple-500/20 text-purple-300 border border-purple-500/30">${c.customerTier || 'Retail'}</span></td>
                <td class="p-4 text-slate-400 font-mono text-xs">${c.email || '-'}</td>
                <td class="p-4 text-slate-300 font-mono">${c.phone || '-'}</td>
                <td class="p-4 text-purple-400 font-mono font-bold">${parseFloat(c.creditLimit || 0).toLocaleString()} ${globalSettings.currencySymbol}</td>
                <td class="p-4 text-center">
                    <button type="button" onclick="openCustomerCreditModal(${c.customerID})" class="bg-cyan-500/10 text-cyan-400 hover:bg-cyan-500/20 border border-cyan-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="فحص الائتمان"><i class="fa-solid fa-chart-pie mr-1"></i> كشف الائتمان</button>
                </td>
                <td class="p-4 text-center space-x-1.5 space-x-reverse">
                    ${canEdit ? `<button type="button" onclick="editCustomer(${c.customerID})" class="bg-purple-500/10 text-purple-700 hover:bg-purple-500/20 border border-purple-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">تعديل</button>` : '<span class="text-slate-400">قراءة فقط</span>'}
                    ${canDelete ? `<button type="button" onclick="deleteCustomer(${c.customerID})" class="bg-rose-500/10 text-rose-700 hover:bg-rose-500/20 border border-rose-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">حذف</button>` : ''}
                </td>
            </tr>`).join('');
    }
    renderPaginationControls('customersPagination', list, 'customers', 'changeCustomersPage');
}

function changeCustomersPage(p) { pageState.customers.current = p; renderCustomers(globalCustomers); }

function openCustomerModal() {
    if (!['Admin', 'Accountant', 'Sales'].includes(currentUserRole)) {
        showToast('إدارة العملاء غير متاحة لدورك.', 'error');
        return;
    }
    document.getElementById('customerModalTitle').innerHTML = '<i class="fa-solid fa-user-tag text-purple-400"></i> إضافة عميل جديد';
    document.getElementById('cId').value = '';
    document.getElementById('cName').value = '';
    document.getElementById('cEmail').value = '';
    document.getElementById('cPhone').value = '';
    document.getElementById('cTaxNumber').value = '';
    document.getElementById('cCreditLimit').value = '100000';
    document.getElementById('cTier').value = 'Retail';
    document.getElementById('customerModal').classList.remove('hidden');
}

function editCustomer(id) {
    if (!['Admin', 'Accountant', 'Sales'].includes(currentUserRole)) {
        showToast('إدارة العملاء غير متاحة لدورك.', 'error');
        return;
    }
    const c = globalCustomers.find(x => x.customerID === id);
    if (!c) return;
    document.getElementById('customerModalTitle').innerHTML = `<i class="fa-solid fa-user-pen text-purple-400"></i> تعديل العميل #${id}`;
    document.getElementById('cId').value = id;
    document.getElementById('cName').value = c.customerName;
    document.getElementById('cEmail').value = c.email || '';
    document.getElementById('cPhone').value = c.phone || '';
    document.getElementById('cTaxNumber').value = c.taxNumber || '';
    document.getElementById('cCreditLimit').value = c.creditLimit;
    document.getElementById('cTier').value = c.customerTier || 'Retail';
    document.getElementById('customerModal').classList.remove('hidden');
}

async function handleCustomerSubmit(e) {
    e.preventDefault();
    if (!['Admin', 'Accountant', 'Sales'].includes(currentUserRole)) {
        showToast('إدارة العملاء غير متاحة لدورك.', 'error');
        return;
    }
    const idVal = document.getElementById('cId').value;
    const payload = {
        customerName: document.getElementById('cName').value.trim(),
        email: document.getElementById('cEmail').value.trim() || null,
        phone: document.getElementById('cPhone').value.trim() || null,
        taxNumber: document.getElementById('cTaxNumber').value.trim() || null,
        creditLimit: parseFloat(document.getElementById('cCreditLimit').value) || 0,
        customerTier: document.getElementById('cTier').value
    };

    let url = `${API_URL}/Customers`;
    let method = 'POST';
    if (idVal && idVal !== "0") {
        payload.customerID = parseInt(idVal, 10);
        url = `${API_URL}/Customers/${payload.customerID}`;
        method = 'PUT';
    }

    try {
        const res = await apiFetch(url, {
            method,
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        if (res.ok || res.status === 204) {
            closeModal('customerModal');
            showToast("تم حفظ العميل بنجاح", "success");
            await loadCustomersTable();
        } else {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "تعذر حفظ العميل", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء حفظ العميل", "error");
    }
}

async function deleteCustomer(id) {
    if (currentUserRole !== 'Admin') {
        showToast('حذف العملاء متاح لمدير النظام فقط.', 'error');
        return;
    }
    if (!confirm(`هل أنت متأكد من حذف العميل #${id}؟`)) return;
    try {
        const res = await apiFetch(`${API_URL}/Customers/${id}`, { method: 'DELETE' });
        if (res.ok || res.status === 204) {
            showToast("تم حذف العميل بنجاح", "success");
            await loadCustomersTable();
        } else {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "تعذر حذف العميل لوجود معاملات", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء حذف العميل", "error");
    }
}

// 8. Universal CSV Export Engine
function exportToCsv(filename, headers, rows) {
    if (!rows || rows.length === 0) {
        showToast("لا توجد بيانات متاحة للتصدير", "error");
        return;
    }
    const processRow = r => r.map(val => {
        let text = val === null || val === undefined ? '' : String(val);
        text = text.replace(/"/g, '""');
        return `"${text}"`;
    }).join(',');

    const csvContent = '\uFEFF' + [headers.map(h => `"${h}"`).join(','), ...rows.map(processRow)].join('\r\n');
    const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = `${filename}_${new Date().toISOString().slice(0, 10)}.csv`;
    link.click();
    showToast("تم تصدير ملف CSV / Excel بنجاح", "success");
}

function exportInvoicesToCSV() {
    const headers = ["معرف الفاتورة", "رقم المستند", "نوع المستند", "اسم العميل", "تاريخ الإصدار", "شروط الدفع", "الحالة", "المجموع الفرعي", "الخصم", "الضريبة", "الإجمالي الكلي", "المدفوع", "المتبقي"];
    const rows = globalInvoices.map(i => [
        i.invoiceID, i.invoiceNumber, i.documentType, i.customerName, i.issueDate ? i.issueDate.slice(0, 10) : '', i.paymentTerms, i.status, i.subTotal, i.totalDiscount, i.totalTax, i.grandTotal, i.paidAmount, i.remainingBalance
    ]);
    exportToCsv("سجل_الفواتير_التجارية", headers, rows);
}

function exportTrialBalanceToCSV() {
    const table = document.getElementById('tbTableBody');
    if (!table) return;
    const trs = Array.from(table.querySelectorAll('tr'));
    const headers = ["كود الحساب", "اسم الحساب", "نوع الحساب", "الرصيد الافتتاحي", "مدين الفترة", "دائن الفترة", "الرصيد الختامي"];
    const rows = trs.map(tr => Array.from(tr.querySelectorAll('td')).map(td => td.innerText.trim()));
    exportToCsv("ميزان_المراجعة", headers, rows);
}

// Warehouses, Suppliers, Purchases, HR, Audit, Settings & Dashboard loaders
async function loadWarehousesTable(loadAllAccessibleBranches = false) {
    try {
        const res = await apiFetch(`${API_URL}/Warehouses`, {
            includeBranchContext: !loadAllAccessibleBranches
        });
        if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل المستودعات.'));
        globalWarehouses = await res.json();
        renderWarehousesTable();
    } catch (error) {
        console.error(error);
        showToast(error.message || 'تعذر تحميل المستودعات.', 'error');
    }
}

function renderWarehousesTable() {
    const tbody = document.getElementById('warehousesTableBody');
    if (!tbody) return;
    if (!globalWarehouses.length) {
        tbody.innerHTML = '<tr><td colspan="5" class="p-6 text-center text-slate-500 font-semibold">لا توجد مستودعات مسجلة</td></tr>';
        return;
    }
    const canManage = currentUserRole === 'Admin' || currentUserRole === 'Warehouse';
    tbody.innerHTML = globalWarehouses.map(w => `
        <tr class="hover:bg-slate-50 border-b border-slate-100">
            <td class="p-4 font-mono text-slate-500">#${w.warehouseID}</td>
            <td class="p-4 font-bold text-slate-900">${escapeHtml(w.warehouseName)}</td>
            <td class="p-4 text-slate-600">${escapeHtml(w.location || '-')}</td>
            <td class="p-4 text-slate-600">${escapeHtml(w.branch?.nameEn || globalBranches.find(branch => Number(branch.branchID) === Number(w.branchID))?.nameEn || w.branch?.code || (w.branchID ? `#${w.branchID}` : 'Unassigned'))}</td>
            <td class="p-4 text-center">
                ${canManage ? `<button type="button" onclick="openWarehouseModal(${w.warehouseID})" class="bg-blue-50 text-blue-700 hover:bg-blue-100 border border-blue-200 px-2.5 py-1 rounded-lg text-xs font-bold">تعديل</button>` : '<span class="text-slate-400">قراءة فقط</span>'}
            </td>
        </tr>`).join('');
}

function openWarehouseModal(id = null) {
    const warehouse = id ? globalWarehouses.find(w => Number(w.warehouseID) === Number(id)) : null;
    const branchSelect = document.getElementById('whBranchId');
    const branches = globalBranches.filter(branch => branch.isActive !== false);
    const unassignedOption = warehouse?.branchID
        ? '<option value="" disabled>غير مرتبط بفرع (للإنشاء فقط)</option>'
        : '<option value="">غير مرتبط بفرع (اختياري للمدير)</option>';
    branchSelect.innerHTML = unassignedOption + branches
        .map(branch => `<option value="${branch.branchID}">${escapeHtml(branch.code)} - ${escapeHtml(branch.nameEn || branch.nameAr)}</option>`)
        .join('');
    branchSelect.required = currentUserRole !== 'Admin';
    document.getElementById('warehouseModalTitle').textContent = warehouse ? 'تعديل مستودع' : 'إضافة مستودع جديد';
    document.getElementById('whId').value = warehouse ? warehouse.warehouseID : '';
    document.getElementById('whName').value = warehouse ? warehouse.warehouseName : '';
    document.getElementById('whLocation').value = warehouse?.location || '';
    const selectedBranchId = warehouse ? warehouse.branchID : currentBranchId;
    branchSelect.value = selectedBranchId ? String(selectedBranchId) : '';
    document.getElementById('warehouseModal').classList.remove('hidden');
}

async function handleWarehouseSubmit(event) {
    event.preventDefault();
    const id = document.getElementById('whId').value;
    const payload = {
        warehouseName: document.getElementById('whName').value.trim(),
        location: document.getElementById('whLocation').value.trim(),
        branchID: Number(document.getElementById('whBranchId').value) || null
    };
    if (!payload.warehouseName) {
        showToast('اسم المستودع مطلوب', 'error');
        return;
    }
    if (currentUserRole !== 'Admin' && !payload.branchID) {
        showToast('يجب اختيار الفرع التابع له المستودع.', 'error');
        return;
    }
    const submitButton = event.currentTarget.querySelector('button[type="submit"]');
    const originalButtonText = submitButton?.textContent;
    if (submitButton) {
        submitButton.disabled = true;
        submitButton.textContent = 'جارٍ الحفظ...';
    }
    try {
        const res = await apiFetch(id ? `${API_URL}/Warehouses/${id}` : `${API_URL}/Warehouses`, {
            method: id ? 'PUT' : 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(id ? { warehouseID: Number(id), ...payload } : payload)
        });
        if (!res.ok) {
            throw new Error(await getApiErrorMessage(res, 'تعذر حفظ المستودع.'));
        }
        closeModal('warehouseModal');
        showToast('تم حفظ المستودع بنجاح', 'success');
        await loadWarehousesTable(true);
    } catch (error) {
        showToast(error.message, 'error');
    } finally {
        if (submitButton) {
            submitButton.disabled = false;
            submitButton.textContent = originalButtonText || 'حفظ المستودع';
        }
    }
}

function updateStockMovementFields() {
    const movementType = document.getElementById('stockMovementType')?.value || 'StockIn';
    const sourceWrap = document.getElementById('stockSourceWarehouseWrap');
    const destinationWrap = document.getElementById('stockDestinationWarehouseWrap');
    const sourceSelect = document.getElementById('stockSourceWarehouse');
    const destinationSelect = document.getElementById('stockDestinationWarehouse');
    const needsSource = movementType !== 'StockIn';
    const needsDestination = movementType !== 'StockOut';
    sourceWrap?.classList.toggle('hidden', !needsSource);
    destinationWrap?.classList.toggle('hidden', !needsDestination);
    if (sourceSelect) sourceSelect.required = needsSource;
    if (destinationSelect) destinationSelect.required = needsDestination;
}

function populateStockMovementSelects() {
    const productSelect = document.getElementById('stockProductId');
    const sourceSelect = document.getElementById('stockSourceWarehouse');
    const destinationSelect = document.getElementById('stockDestinationWarehouse');
    if (productSelect) {
        productSelect.innerHTML = '<option value="">اختر الصنف</option>' + globalProducts
            .filter(product => product.isActive !== false)
            .map(product => `<option value="${product.productID}">${escapeHtml(product.sku)} - ${escapeHtml(product.productName)}</option>`)
            .join('');
    }
    const warehouseOptions = '<option value="">اختر المستودع</option>' + stockWarehouses
        .map(warehouse => {
            const branchName = warehouse.branch?.nameEn ||
                globalBranches.find(branch => Number(branch.branchID) === Number(warehouse.branchID))?.nameEn ||
                warehouse.branch?.code || (warehouse.branchID ? `#${warehouse.branchID}` : 'No Branch');
            return `<option value="${warehouse.warehouseID}">${escapeHtml(warehouse.warehouseName)} — ${escapeHtml(branchName)}</option>`;
        })
        .join('');
    if (sourceSelect) sourceSelect.innerHTML = warehouseOptions;
    if (destinationSelect) destinationSelect.innerHTML = warehouseOptions;
    updateStockMovementFields();
}

async function loadStockModule() {
    setStatusMessage('stockStatus', 'Loading products, warehouses, and stock movements...');
    try {
        const [productsResponse, warehousesResponse, movementsResponse] = await Promise.all([
            apiFetch(`${API_URL}/Products`),
            apiFetch(`${API_URL}/Warehouses`, { includeBranchContext: false }),
            apiFetch(`${API_URL}/StockMovements?limit=100`)
        ]);
        if (!productsResponse.ok) throw new Error(await getApiErrorMessage(productsResponse, 'Could not load products.'));
        if (!warehousesResponse.ok) throw new Error(await getApiErrorMessage(warehousesResponse, 'Could not load authorized warehouses.'));
        if (!movementsResponse.ok) throw new Error(await getApiErrorMessage(movementsResponse, 'Could not load stock movements.'));

        globalProducts = await productsResponse.json();
        stockWarehouses = await warehousesResponse.json();
        globalStockMovements = await movementsResponse.json();
        populateStockMovementSelects();
        renderStockMovements();
        setStatusMessage('stockStatus', `Loaded ${globalStockMovements.length} recent movements. The selected branch filters the movement history.`);
    } catch (error) {
        console.error(error);
        setStatusMessage('stockStatus', error.message || 'Could not load inventory data.', true);
    }
}

function renderStockMovements() {
    const tbody = document.getElementById('stockMovementsTableBody');
    if (!tbody) return;
    if (!globalStockMovements.length) {
        tbody.innerHTML = '<tr><td colspan="8" class="p-6 text-center text-slate-500">No stock movements match the selected filters.</td></tr>';
        return;
    }
    const movementLabels = { StockIn: 'Stock In', StockOut: 'Stock Out', Transfer: 'Transfer' };
    const warehouseName = id => id
        ? stockWarehouses.find(warehouse => Number(warehouse.warehouseID) === Number(id))?.warehouseName || `#${id}`
        : '—';
    tbody.innerHTML = globalStockMovements.map(movement => {
        const product = globalProducts.find(item => Number(item.productID) === Number(movement.productID));
        return `<tr class="border-b border-slate-200 hover:bg-slate-50">
            <td class="p-3 font-mono">#${movement.stockMovementID}</td>
            <td class="p-3 font-bold">${escapeHtml(product?.productName || `الصنف #${movement.productID}`)}</td>
            <td class="p-3">${escapeHtml(movementLabels[movement.movementType] || movement.movementType)}</td>
            <td class="p-3">${escapeHtml(warehouseName(movement.sourceWarehouseID))}</td>
            <td class="p-3">${escapeHtml(warehouseName(movement.destinationWarehouseID))}</td>
            <td class="p-3 font-mono" dir="ltr">${Number(movement.quantity).toLocaleString('en-US', { maximumFractionDigits: 0 })}</td>
            <td class="p-3 font-mono">${escapeHtml(movement.reference || '—')}</td>
            <td class="p-3 text-xs">${movement.createdAt ? new Date(movement.createdAt).toLocaleString('en-US') : '—'}</td>
        </tr>`;
    }).join('');
}

async function handleStockMovementSubmit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    if (!form.reportValidity()) return;

    const movementType = document.getElementById('stockMovementType').value;
    const sourceValue = document.getElementById('stockSourceWarehouse').value;
    const destinationValue = document.getElementById('stockDestinationWarehouse').value;
    const payload = {
        productID: Number(document.getElementById('stockProductId').value),
        movementType,
        sourceWarehouseID: movementType === 'StockIn' ? null : Number(sourceValue),
        destinationWarehouseID: movementType === 'StockOut' ? null : Number(destinationValue),
        quantity: Number(document.getElementById('stockMovementQuantity').value),
        reference: document.getElementById('stockMovementReference').value.trim() || null,
        reason: document.getElementById('stockMovementReason').value.trim() || null
    };
    if (!Number.isInteger(payload.quantity) || payload.quantity <= 0) {
        showToast('Quantity must be a positive whole number.', 'error');
        return;
    }
    if (movementType === 'Transfer' && payload.sourceWarehouseID === payload.destinationWarehouseID) {
        showToast('Source and destination warehouses must be different.', 'error');
        return;
    }

    const submitButton = form.querySelector('button[type="submit"]');
    const originalButtonText = submitButton?.textContent;
    if (submitButton) {
        submitButton.disabled = true;
        submitButton.textContent = 'Recording movement...';
    }
    setStatusMessage('stockStatus', 'Validating stock and recording the movement...');
    try {
        const response = await apiFetch(`${API_URL}/StockMovements`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not record the stock movement.'));
        showToast('Stock movement recorded.', 'success');
        document.getElementById('stockMovementQuantity').value = '';
        document.getElementById('stockMovementReference').value = '';
        document.getElementById('stockMovementReason').value = '';
        await loadStockModule();
    } catch (error) {
        setStatusMessage('stockStatus', error.message || 'تعذر تسجيل حركة المخزون.', true);
        if (!/صلاحية|مصرح|Forbidden/i.test(error.message || '')) showToast(error.message || 'تعذر تسجيل الحركة.', 'error');
    } finally {
        if (submitButton) {
            submitButton.disabled = false;
            submitButton.textContent = originalButtonText || 'تسجيل الحركة';
        }
    }
}

async function loadPricingMatrix() {
    setStatusMessage('pricingStatus', 'Loading the pricing matrix...');
    try {
        const [pricesResponse, productsResponse, customersResponse] = await Promise.all([
            apiFetch(`${API_URL}/ProductPrices`),
            apiFetch(`${API_URL}/Products`),
            apiFetch(`${API_URL}/Customers`)
        ]);
        if (!pricesResponse.ok) throw new Error(await getApiErrorMessage(pricesResponse, 'Could not load the pricing matrix.'));
        if (!productsResponse.ok) throw new Error(await getApiErrorMessage(productsResponse, 'Could not load products.'));
        if (!customersResponse.ok) throw new Error(await getApiErrorMessage(customersResponse, 'Could not load customers.'));
        globalProductPrices = await pricesResponse.json();
        globalProducts = await productsResponse.json();
        globalCustomers = await customersResponse.json();
        populatePricingSelects();
        renderPricingMatrix();
        setStatusMessage('pricingStatus', `Loaded ${globalProductPrices.length} prices across your authorized branches.`);
    } catch (error) {
        console.error(error);
        setStatusMessage('pricingStatus', error.message || 'Could not load the pricing matrix.', true);
    }
}

function populatePricingSelects() {
    const productSelect = document.getElementById('priceProductId');
    const customerSelect = document.getElementById('priceCustomerId');
    const branchSelect = document.getElementById('priceBranchId');
    const filterSelect = document.getElementById('pricingFilterBranchId');
    if (productSelect) {
        productSelect.innerHTML = '<option value="">اختر الصنف</option>' + globalProducts
            .filter(product => product.isActive !== false)
            .map(product => `<option value="${product.productID}">${escapeHtml(product.sku)} - ${escapeHtml(product.productName)}</option>`)
            .join('');
    }
    if (customerSelect) {
        customerSelect.innerHTML = '<option value="">سعر عام (بدون عميل محدد)</option>' + globalCustomers
            .map(customer => `<option value="${customer.customerID}">${escapeHtml(customer.customerName)}</option>`)
            .join('');
    }
    if (branchSelect) {
        branchSelect.innerHTML = '<option value="">عام — جميع الفروع المصرح بها</option>' + globalBranches
            .filter(branch => branch.isActive !== false)
            .map(branch => `<option value="${branch.branchID}">${escapeHtml(branch.code)} - ${escapeHtml(branch.nameEn || branch.nameAr)}</option>`)
            .join('');
        branchSelect.value = currentBranchId ? String(currentBranchId) : '';
    }
    if (filterSelect) {
        const previousValue = filterSelect.value;
        const activeBranches = globalBranches.filter(branch => branch.isActive !== false);
        filterSelect.innerHTML = '<option value="">كل النطاقات المصرح بها</option>' + activeBranches
            .map(branch => `<option value="${branch.branchID}">${escapeHtml(branch.code)} - ${escapeHtml(branch.nameEn || branch.nameAr)}</option>`)
            .join('');
        const canPreservePrevious = pricingFilterInitialized && Array.from(filterSelect.options).some(option => option.value === previousValue);
        filterSelect.value = canPreservePrevious
            ? previousValue
            : currentBranchId ? String(currentBranchId) : '';
        pricingFilterInitialized = true;
    }
}

function renderPricingMatrix() {
    const tbody = document.getElementById('pricingMatrixTableBody');
    if (!tbody) return;
    const filterBranchId = Number(document.getElementById('pricingFilterBranchId')?.value) || null;
    const visiblePrices = globalProductPrices.filter(price =>
        !filterBranchId || !price.branchID || Number(price.branchID) === filterBranchId);
    if (!visiblePrices.length) {
        tbody.innerHTML = '<tr><td colspan="8" class="p-6 text-center text-slate-500">لا توجد أسعار مخصصة. يمكن استخدام السعر الأساسي للصنف.</td></tr>';
        return;
    }
    const canManage = currentUserRole === 'Admin';
    const tierNames = { Retail: 'تجزئة', Wholesale: 'جملة', Special: 'خاص', Custom: 'مخصص' };
    tbody.innerHTML = visiblePrices.map(price => {
        const product = globalProducts.find(item => Number(item.productID) === Number(price.productID));
        const customer = globalCustomers.find(item => Number(item.customerID) === Number(price.customerID));
        const branch = globalBranches.find(item => Number(item.branchID) === Number(price.branchID));
        return `<tr class="border-b border-slate-200 hover:bg-slate-50">
            <td class="p-3 font-bold">${escapeHtml(product?.productName || `الصنف #${price.productID}`)}</td>
            <td class="p-3">${escapeHtml(tierNames[price.priceTier] || price.priceTier)}</td>
            <td class="p-3">${escapeHtml(customer?.customerName || (price.customerID ? `العميل #${price.customerID}` : 'سعر عام'))}</td>
            <td class="p-3">${escapeHtml(branch?.nameEn || (price.branchID ? `Branch #${price.branchID}` : 'All Branches'))}</td>
            <td class="p-3 font-mono font-bold" dir="ltr">${formatCurrency(price.unitPrice, price.currencyCode)}</td>
            <td class="p-3 font-mono">${escapeHtml(price.currencyCode)}</td>
            <td class="p-3">${price.isActive ? 'نشط' : 'غير نشط'}</td>
            <td class="p-3 text-center">${canManage ? `<button type="button" onclick="editProductPrice(${price.productPriceID})" class="text-blue-700 font-bold px-2">تعديل</button><button type="button" onclick="deleteProductPrice(${price.productPriceID})" class="text-rose-700 font-bold px-2">حذف</button>` : 'قراءة فقط'}</td>
        </tr>`;
    }).join('');
}

function editProductPrice(id) {
    if (currentUserRole !== 'Admin') {
        showToast('إدارة مصفوفة الأسعار متاحة لمدير النظام فقط.', 'error');
        return;
    }
    const price = globalProductPrices.find(item => Number(item.productPriceID) === Number(id));
    if (!price) return;
    document.getElementById('priceId').value = price.productPriceID;
    document.getElementById('priceProductId').value = String(price.productID);
    document.getElementById('priceCustomerId').value = price.customerID ? String(price.customerID) : '';
    document.getElementById('priceBranchId').value = price.branchID ? String(price.branchID) : '';
    document.getElementById('priceTier').value = price.priceTier;
    document.getElementById('priceCurrency').value = price.currencyCode;
    document.getElementById('priceUnitPrice').value = price.unitPrice;
    document.getElementById('priceIsActive').checked = price.isActive;
    document.getElementById('btnSaveProductPrice').textContent = 'تحديث السعر';
    document.getElementById('priceProductId').focus();
}

async function handleProductPriceSubmit(event) {
    event.preventDefault();
    if (currentUserRole !== 'Admin') {
        showToast('إدارة مصفوفة الأسعار متاحة لمدير النظام فقط.', 'error');
        return;
    }
    const form = event.currentTarget;
    if (!form.reportValidity()) return;
    const id = document.getElementById('priceId').value;
    const payload = {
        productID: Number(document.getElementById('priceProductId').value),
        customerID: Number(document.getElementById('priceCustomerId').value) || null,
        branchID: Number(document.getElementById('priceBranchId').value) || null,
        priceTier: document.getElementById('priceTier').value,
        currencyCode: document.getElementById('priceCurrency').value.trim().toUpperCase(),
        unitPrice: Number(document.getElementById('priceUnitPrice').value),
        isActive: document.getElementById('priceIsActive').checked
    };
    const submitButton = document.getElementById('btnSaveProductPrice');
    const originalButtonText = submitButton.textContent;
    submitButton.disabled = true;
    submitButton.textContent = 'جارٍ الحفظ...';
    setStatusMessage('pricingStatus', 'جارٍ حفظ السعر والتحقق من عدم تكراره...');
    try {
        const response = await apiFetch(`${API_URL}/ProductPrices${id ? `/${id}` : ''}`, {
            method: id ? 'PUT' : 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload),
            includeBranchContext: false
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر حفظ السعر.'));
        form.reset();
        document.getElementById('priceId').value = '';
        document.getElementById('priceIsActive').checked = true;
        document.getElementById('btnSaveProductPrice').textContent = 'إضافة السعر';
        const filterSelect = document.getElementById('pricingFilterBranchId');
        if (filterSelect) {
            filterSelect.value = payload.branchID ? String(payload.branchID) : '';
            pricingFilterInitialized = true;
        }
        showToast(id ? 'تم تحديث السعر بنجاح.' : 'تمت إضافة السعر بنجاح.', 'success');
        await loadPricingMatrix();
    } catch (error) {
        setStatusMessage('pricingStatus', error.message || 'تعذر حفظ السعر.', true);
        if (!/صلاحية|مصرح|Forbidden/i.test(error.message || '')) showToast(error.message || 'تعذر حفظ السعر.', 'error');
    } finally {
        submitButton.disabled = false;
        submitButton.textContent = document.getElementById('priceId').value ? originalButtonText : 'إضافة السعر';
    }
}

async function deleteProductPrice(id) {
    if (currentUserRole !== 'Admin') {
        showToast('إدارة مصفوفة الأسعار متاحة لمدير النظام فقط.', 'error');
        return;
    }
    if (!confirm('هل تريد حذف هذا السعر من مصفوفة الأسعار؟')) return;
    try {
        const response = await apiFetch(`${API_URL}/ProductPrices/${id}`, { method: 'DELETE', includeBranchContext: false });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر حذف السعر.'));
        showToast('تم حذف السعر.', 'success');
        await loadPricingMatrix();
    } catch (error) {
        setStatusMessage('pricingStatus', error.message || 'تعذر حذف السعر.', true);
        if (!/صلاحية|مصرح|Forbidden/i.test(error.message || '')) showToast(error.message || 'تعذر حذف السعر.', 'error');
    }
}

async function loadFinanceForecast() {
    const historyMonths = Number(document.getElementById('forecastHistoryMonths')?.value || 12);
    const forecastMonths = Number(document.getElementById('forecastMonths')?.value || 3);
    if (!Number.isInteger(historyMonths) || historyMonths < 1 || historyMonths > 36 ||
        !Number.isInteger(forecastMonths) || forecastMonths < 1 || forecastMonths > 12) {
        setStatusMessage('forecastStatus', 'History must be 1–36 months and forecast must be 1–12 months.', true);
        return;
    }
    const button = document.getElementById('btnLoadForecast');
    if (button) button.disabled = true;
    setStatusMessage('forecastStatus', 'Loading historical data and calculating the forecast…');
    try {
        const params = new URLSearchParams({ historyMonths: String(historyMonths), forecastMonths: String(forecastMonths) });
        const response = await apiFetch(`${API_URL}/Finance/Forecast?${params}`);
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not load the financial forecast.'));
        const forecast = await response.json();
        renderFinanceForecast(forecast);
        const methodNames = { LinearTrend: 'Linear trend', HistoricalAverage: 'Historical average', NoHistory: 'Insufficient historical data' };
        const branch = currentBranchId ? globalBranches.find(item => Number(item.branchID) === Number(currentBranchId))?.nameEn : 'All Authorized Branches';
        setStatusMessage('forecastStatus', `${methodNames[forecast.method] || forecast.method} — ${forecast.observedMonths} observed months — branch: ${branch || `#${currentBranchId}`}`);
    } catch (error) {
        console.error(error);
        setStatusMessage('forecastStatus', error.message || 'Could not load the financial forecast.', true);
    } finally {
        if (button) button.disabled = false;
    }
}

function renderFinanceForecast(data) {
    const tbody = document.getElementById('forecastTableBody');
    if (tbody) {
        const rows = [
            ...(data.historical || []).map(item => ({ ...item, category: 'Actual' })),
            ...(data.forecast || []).map(item => ({ ...item, category: 'Forecast' }))
        ];
        tbody.innerHTML = rows.length ? rows.map(item => `
            <tr class="border-b border-slate-200 ${item.category === 'Forecast' ? 'bg-indigo-950/30' : ''}">
                <td class="p-3 font-mono">${escapeHtml(item.month)}</td>
                <td class="p-3">${item.category}</td>
                <td class="p-3 font-mono text-emerald-700" dir="ltr">${formatCurrency(item.revenue)}</td>
                <td class="p-3 font-mono text-rose-700" dir="ltr">${formatCurrency(item.expenses)}</td>
                <td class="p-3 font-mono font-bold ${item.netProfit >= 0 ? 'text-blue-700' : 'text-rose-700'}" dir="ltr">${formatCurrency(item.netProfit)}</td>
            </tr>`).join('') : '<tr><td colspan="5" class="p-6 text-center text-slate-500">No data for the selected period.</td></tr>';
    }
    const methodNames = { LinearTrend: 'Linear trend', HistoricalAverage: 'Historical average', NoHistory: 'Insufficient historical data' };
    const method = document.getElementById('forecastMethod');
    if (method) method.textContent = methodNames[data.method] || data.method || '—';
    const chart = document.getElementById('financeForecastChart');
    if (!chart || typeof Chart === 'undefined') return;
    if (forecastChartInst) forecastChartInst.destroy();

    const historical = data.historical || [];
    const projection = data.forecast || [];
    const labels = [...historical, ...projection].map(item => item.month);
    const values = (field, list) => list.map(item => Number(item[field]) || 0);
    const emptyValues = count => Array(count).fill(null);
    const datasets = [
        { label: 'Actual Revenue', data: [...values('revenue', historical), ...emptyValues(projection.length)], borderColor: '#2dd4bf', backgroundColor: '#2dd4bf', tension: 0.25 },
        { label: 'Forecast Revenue', data: [...emptyValues(historical.length), ...values('revenue', projection)], borderColor: '#2dd4bf', backgroundColor: '#2dd4bf', borderDash: [6, 4], tension: 0.25 },
        { label: 'Actual Expenses', data: [...values('expenses', historical), ...emptyValues(projection.length)], borderColor: '#fb7185', backgroundColor: '#fb7185', tension: 0.25 },
        { label: 'Forecast Expenses', data: [...emptyValues(historical.length), ...values('expenses', projection)], borderColor: '#fb7185', backgroundColor: '#fb7185', borderDash: [6, 4], tension: 0.25 },
        { label: 'Forecast Net Profit', data: [...emptyValues(historical.length), ...values('netProfit', projection)], borderColor: '#a78bfa', backgroundColor: '#a78bfa', borderDash: [6, 4], tension: 0.25 }
    ];
    forecastChartInst = new Chart(chart.getContext('2d'), {
        type: 'line',
        data: { labels, datasets },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            interaction: { intersect: false, mode: 'index' },
            plugins: { legend: { position: 'bottom', labels: { color: '#cbd5e1', font: { family: 'Inter' } } } },
            scales: { y: { ticks: { callback: value => Number(value).toLocaleString('en-US') } } }
        }
    });
}

async function loadCostCenters() {
    try {
        const res = await apiFetch(`${API_URL}/CostCenters`);
        if (!res.ok) throw new Error();
        globalCostCenters = await res.json();
        renderCostCenters(globalCostCenters);
    } catch (e) {
        console.error(e);
        showToast('تعذر تحميل مراكز التكلفة', 'error');
    }
}

function renderCostCenters(list) {
    const tbody = document.getElementById('costCentersTableBody');
    if (!tbody) return;
    if (!list || list.length === 0) {
        tbody.innerHTML = '<tr><td colspan="5" class="p-6 text-center text-slate-500 font-semibold">لا توجد مراكز تكلفة مسجلة</td></tr>';
        return;
    }
    tbody.innerHTML = list.map(cc => `
        <tr class="hover:bg-slate-50 border-b border-slate-100">
            <td class="p-4 font-mono text-slate-500">#${cc.costCenterID}</td>
            <td class="p-4 font-mono font-bold text-blue-700">${cc.code}</td>
            <td class="p-4 font-bold text-slate-900">${cc.name}</td>
            <td class="p-4">
                <span class="px-2 py-0.5 rounded text-[10px] font-bold ${cc.isActive ? 'bg-emerald-50 text-emerald-700 border border-emerald-200' : 'bg-rose-50 text-rose-700 border border-rose-200'}">${cc.isActive ? 'نشط' : 'معطل'}</span>
            </td>
            <td class="p-4 text-center">
                <button type="button" onclick="openCostCenterModal(${cc.costCenterID})" class="bg-blue-50 text-blue-700 hover:bg-blue-100 border border-blue-200 px-2.5 py-1 rounded-lg text-xs font-bold">تعديل</button>
            </td>
        </tr>`).join('');
}

function openCostCenterModal(id = null) {
    const cc = id ? globalCostCenters.find(c => Number(c.costCenterID) === Number(id)) : null;
    document.getElementById('ccModalTitle').textContent = cc ? 'تعديل مركز تكلفة' : 'إضافة مركز تكلفة';
    document.getElementById('ccId').value = cc ? cc.costCenterID : '';
    document.getElementById('ccCode').value = cc ? cc.code : '';
    document.getElementById('ccName').value = cc ? cc.name : '';
    document.getElementById('ccIsActive').checked = cc ? !!cc.isActive : true;
    document.getElementById('costCenterModal').classList.remove('hidden');
}

async function handleCostCenterSubmit(event) {
    event.preventDefault();
    const id = document.getElementById('ccId').value;
    const payload = {
        costCenterID: id ? Number(id) : 0,
        code: document.getElementById('ccCode').value.trim(),
        name: document.getElementById('ccName').value.trim(),
        isActive: document.getElementById('ccIsActive').checked
    };
    if (!payload.code || !payload.name) {
        showToast('كود واسم مركز التكلفة مطلوبان', 'error');
        return;
    }
    try {
        const res = await apiFetch(id ? `${API_URL}/CostCenters/${id}` : `${API_URL}/CostCenters`, {
            method: id ? 'PUT' : 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            throw new Error(err.message || 'تعذر حفظ مركز التكلفة');
        }
        closeModal('costCenterModal');
        showToast('تم حفظ مركز التكلفة بنجاح', 'success');
        await loadCostCenters();
    } catch (error) {
        showToast(error.message, 'error');
    }
}

async function loadUsersTable() {
    try {
        if (!globalBranches.length) await loadBranches();
        const res = await apiFetch(`${API_URL}/Users`);
        if (!res.ok) throw new Error();
        globalUsers = await res.json();
        renderUsersTable();
    } catch (e) {
        console.error(e);
        showToast('تعذر تحميل المستخدمين', 'error');
    }
}

async function showSecurityTab(tab) {
    const usersPanel = document.getElementById('securityUsersPanel');
    const permissionsPanel = document.getElementById('securityPermissionsPanel');
    const usersButton = document.getElementById('securityTabUsers');
    const permissionsButton = document.getElementById('securityTabPermissions');
    const showPermissions = tab === 'permissions';
    usersPanel?.classList.toggle('hidden', showPermissions);
    permissionsPanel?.classList.toggle('hidden', !showPermissions);
    usersButton?.classList.toggle('bg-sky-700', !showPermissions);
    usersButton?.classList.toggle('text-white', !showPermissions);
    usersButton?.classList.toggle('bg-slate-100', showPermissions);
    usersButton?.classList.toggle('text-slate-700', showPermissions);
    permissionsButton?.classList.toggle('bg-teal-700', showPermissions);
    permissionsButton?.classList.toggle('text-white', showPermissions);
    permissionsButton?.classList.toggle('bg-slate-100', !showPermissions);
    permissionsButton?.classList.toggle('text-slate-700', !showPermissions);
    if (showPermissions) {
        if (!globalRolePermissionMatrix.length) await loadRolePermissionMatrix();
        else renderRolePermissionMatrix();
    }
}

const permissionRoleOrder = ['Admin', 'Accountant', 'Sales', 'Warehouse', 'User'];
const permissionModuleLabels = {
    Dashboard: 'لوحة الأداء', Finance: 'المالية', Accounting: 'المحاسبة وشجرة الحسابات',
    Sales: 'المبيعات والفواتير', Inventory: 'المنتجات والمخزون والتسعير',
    Warehouses: 'المخازن والفروع', Purchases: 'المشتريات والموردون', HR: 'الموارد البشرية والرواتب',
    Security: 'الأمان وسجل التدقيق', Branches: 'الفروع', Customers: 'العملاء', Settings: 'الإعدادات'
};
const permissionActionLabels = { View: 'View', Create: 'Create', Edit: 'Edit', Approve: 'Approve / Post', Delete: 'Delete' };

async function loadRolePermissionMatrix() {
    const tbody = document.getElementById('rolePermissionMatrixBody');
    if (tbody) tbody.innerHTML = '<tr><td colspan="7" class="p-6 text-center text-slate-500">جارٍ تحميل الصلاحيات...</td></tr>';
    try {
        const response = await apiFetch(`${API_URL}/RolePermissions`);
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر تحميل مصفوفة الصلاحيات.'));
        globalRolePermissionMatrix = await response.json();
        renderRolePermissionMatrix();
    } catch (error) {
        if (tbody) tbody.innerHTML = `<tr><td colspan="7" class="p-6 text-center text-rose-700">${escapeHtml(error.message)}</td></tr>`;
        showToast(error.message || 'تعذر تحميل مصفوفة الصلاحيات.', 'error');
    }
}

function renderRolePermissionMatrix() {
    const tbody = document.getElementById('rolePermissionMatrixBody');
    if (!tbody) return;
    const groups = new Map();
    globalRolePermissionMatrix.forEach(row => {
        const key = `${row.module}|${row.action}`;
        if (!groups.has(key)) groups.set(key, { module: row.module, action: row.action, permissions: new Map() });
        groups.get(key).permissions.set(row.role, row);
    });

    tbody.innerHTML = Array.from(groups.values()).map(group => `
        <tr class="border-b border-slate-100 hover:bg-sky-50/60">
            <td class="p-3 font-bold text-slate-800">${escapeHtml(permissionModuleLabels[group.module] || group.module)}</td>
            <td class="p-3 text-slate-600">${escapeHtml(permissionActionLabels[group.action] || group.action)}</td>
            ${permissionRoleOrder.map(role => {
                const item = group.permissions.get(role);
                const checked = role === 'Admin' || !!item?.isAllowed;
                return `<td class="p-3 text-center"><input type="checkbox" aria-label="${escapeHtml(role)}: ${escapeHtml(group.module)} ${escapeHtml(group.action)}" ${checked ? 'checked' : ''} ${role === 'Admin' || !item ? 'disabled' : ''} onchange="updateRolePermission('${escapeHtml(role)}','${escapeHtml(group.module)}','${escapeHtml(group.action)}',this.checked)" class="h-4 w-4 accent-teal-700"></td>`;
            }).join('')}
        </tr>`).join('');
}

function updateRolePermission(role, module, action, isAllowed) {
    const permission = globalRolePermissionMatrix.find(row => row.role === role && row.module === module && row.action === action);
    if (permission) permission.isAllowed = isAllowed;
}

async function saveRolePermissionMatrix() {
    const button = document.getElementById('btnSaveRolePermissions');
    if (button) button.disabled = true;
    try {
        const permissions = globalRolePermissionMatrix
            .filter(row => row.role !== 'Admin')
            .map(({ role, module, action, isAllowed }) => ({ role, module, action, isAllowed }));
        const response = await apiFetch(`${API_URL}/RolePermissions`, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ permissions })
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر حفظ مصفوفة الصلاحيات.'));
        globalRolePermissionMatrix = await response.json();
        renderRolePermissionMatrix();
        showToast('تم حفظ الصلاحيات وتطبيقها من الخادم.', 'success');
    } catch (error) {
        showToast(error.message || 'تعذر حفظ مصفوفة الصلاحيات.', 'error');
    } finally {
        if (button) button.disabled = false;
    }
}

function renderUsersTable() {
    const tbody = document.getElementById('usersTableBody');
    if (!tbody) return;
    if (!globalUsers.length) {
        tbody.innerHTML = '<tr><td colspan="9" class="p-6 text-center text-slate-500 font-semibold">لا يوجد مستخدمون</td></tr>';
        return;
    }
    tbody.innerHTML = globalUsers.map(user => `
        <tr class="hover:bg-slate-50 border-b border-slate-100">
            <td class="p-4 font-mono text-slate-500">#${escapeHtml(user.id)}</td>
            <td class="p-4 font-mono font-bold text-blue-700">${escapeHtml(user.username)}</td>
            <td class="p-4 text-slate-600 font-mono text-xs">${escapeHtml(user.email || '-')}</td>
            <td class="p-4 font-bold text-slate-900">${escapeHtml(user.fullName)}</td>
            <td class="p-4"><span class="px-2 py-0.5 rounded text-[10px] font-bold bg-blue-50 text-blue-700 border border-blue-200">${escapeHtml(user.role)}</span></td>
            <td class="p-4 text-slate-600">${(user.branchIds || []).length
                ? (user.branchIds || []).map(id => globalBranches.find(branch => Number(branch.branchID) === Number(id))?.nameEn || `#${id}`).map(name => escapeHtml(name)).join(', ')
                : 'No Branch Access'}</td>
            <td class="p-4"><span class="px-2 py-0.5 rounded text-[10px] font-bold ${user.isActive ? 'bg-emerald-50 text-emerald-700 border border-emerald-200' : 'bg-rose-50 text-rose-700 border border-rose-200'}">${user.isActive ? 'نشط' : 'معطل'}</span></td>
            <td class="p-4 text-slate-500 text-xs">${escapeHtml(user.createdAt ? String(user.createdAt).slice(0, 10) : '-')}</td>
            <td class="p-4 text-center">
                <button type="button" onclick="openUserModal(${user.id})" class="bg-blue-50 text-blue-700 hover:bg-blue-100 border border-blue-200 px-2.5 py-1 rounded-lg text-xs font-bold">تعديل</button>
            </td>
        </tr>`).join('');
}

function openUserModal(id = null) {
    const user = id ? globalUsers.find(u => Number(u.id) === Number(id)) : null;
    document.getElementById('userModalTitle').textContent = user ? 'تعديل بيانات المستخدم' : 'إضافة مستخدم جديد';
    document.getElementById('uId').value = user ? user.id : '';
    const usernameInput = document.getElementById('uUsername');
    usernameInput.value = user ? user.username : '';
    usernameInput.disabled = !!user;
    document.getElementById('uEmail').value = user?.email || '';
    document.getElementById('uFullName').value = user?.fullName || '';
    document.getElementById('uRole').value = user?.role || 'User';
    document.getElementById('uIsActive').checked = user ? !!user.isActive : true;
    const branchSelect = document.getElementById('uBranchIds');
    if (branchSelect) {
        const selectedBranchIds = new Set((user?.branchIds || []).map(Number));
        branchSelect.innerHTML = globalBranches.filter(branch => branch.isActive !== false).map(branch =>
            `<option value="${Number(branch.branchID)}" ${selectedBranchIds.has(Number(branch.branchID)) ? 'selected' : ''}>${escapeHtml(branch.nameEn || branch.nameAr || branch.name || `#${branch.branchID}`)}${branch.code ? ` (${escapeHtml(branch.code)})` : ''}</option>`
        ).join('');
    }
    const passwordInput = document.getElementById('uPassword');
    passwordInput.value = '';
    passwordInput.required = !user;
    document.getElementById('uPasswordHint').textContent = user ? '(اتركها فارغة للإبقاء على كلمة المرور الحالية)' : '(8 أحرف فأكثر)';
    document.getElementById('userModal').classList.remove('hidden');
}

async function handleUserSubmit(event) {
    event.preventDefault();
    const id = document.getElementById('uId').value;
    const password = document.getElementById('uPassword').value;
    const basePayload = {
        fullName: document.getElementById('uFullName').value.trim(),
        email: document.getElementById('uEmail').value.trim() || null,
        role: document.getElementById('uRole').value,
        isActive: document.getElementById('uIsActive').checked,
        branchIds: Array.from(document.getElementById('uBranchIds')?.selectedOptions || [])
            .map(option => Number(option.value))
    };
    const payload = id
        ? { ...basePayload, password: password || null }
        : {
            ...basePayload,
            username: document.getElementById('uUsername').value.trim(),
            password
        };

    if (!id && (!payload.username || !payload.password || !payload.fullName)) {
        showToast('اسم المستخدم والاسم الكامل وكلمة المرور مطلوبة', 'error');
        return;
    }

    try {
        const res = await apiFetch(id ? `${API_URL}/Users/${id}` : `${API_URL}/Users`, {
            method: id ? 'PUT' : 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            throw new Error(err.message || 'تعذر حفظ المستخدم');
        }
        closeModal('userModal');
        showToast('تم حفظ المستخدم بنجاح', 'success');
        await loadUsersTable();
    } catch (error) {
        showToast(error.message, 'error');
    }
}

async function loadSuppliersTable() {
    const res = await apiFetch(`${API_URL}/Suppliers`);
    if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل الموردين.'));
    globalSuppliers = await res.json();
}

async function loadPurchasesTable() {
    const res = await apiFetch(`${API_URL}/PurchaseOrders`);
    if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل أوامر الشراء.'));
    globalPurchaseOrders = await res.json();
}

async function loadPurchasesModule() {
    const status = document.getElementById('purchasesStatus');
    if (status) status.textContent = 'Loading suppliers and purchase orders...';
    try {
        await Promise.all([loadSuppliersTable(), loadPurchasesTable()]);
        const suppliersBody = document.getElementById('suppliersTableBody');
        if (suppliersBody) suppliersBody.innerHTML = globalSuppliers.map(supplier => `
            <tr class="border-b border-slate-100"><td class="p-3 font-bold">${escapeHtml(supplier.supplierName || '')}</td>
            <td class="p-3">${escapeHtml(supplier.contactPerson || '—')}</td><td class="p-3 font-mono" dir="ltr">${escapeHtml(supplier.phone || '—')}</td>
            <td class="p-3 font-mono">${escapeHtml(supplier.email || '—')}</td></tr>`).join('') ||
            '<tr><td colspan="4" class="p-5 text-center text-slate-500">No suppliers found.</td></tr>';
        const purchaseBody = document.getElementById('purchaseOrdersTableBody');
        if (purchaseBody) purchaseBody.innerHTML = globalPurchaseOrders.map(order => `
            <tr class="border-b border-slate-100"><td class="p-3 font-mono font-bold">${escapeHtml(order.orderNumber || `#${order.purchaseOrderID}`)}</td>
            <td class="p-3">${order.orderDate ? new Date(order.orderDate).toLocaleDateString('en-US') : '—'}</td>
            <td class="p-3">${escapeHtml(order.branch?.nameEn || globalBranches.find(branch => Number(branch.branchID) === Number(order.branchID))?.nameEn || order.branch?.code || (order.branchID ? `#${order.branchID}` : 'Unassigned'))}</td>
            <td class="p-3 font-mono" dir="ltr">${formatCurrency(order.totalAmount)}</td>
            <td class="p-3"><span class="status-badge rounded-full bg-sky-50 px-2 py-1 text-sky-800">${escapeHtml(order.status || '—')}</span></td></tr>`).join('') ||
            '<tr><td colspan="5" class="p-5 text-center text-slate-500">No purchase orders found.</td></tr>';
        if (status) status.textContent = `Loaded ${globalSuppliers.length} suppliers and ${globalPurchaseOrders.length} purchase orders.`;
    } catch (error) {
        if (status) status.textContent = error.message || 'Could not load purchasing data.';
        showToast(error.message || 'Could not load purchasing data.', 'error');
    }
}

async function loadHrModule() {
    const status = document.getElementById('hrStatus');
    if (status) status.textContent = 'Loading employees and payroll...';
    try {
        const [employeeResponse, payrollResponse] = await Promise.all([
            apiFetch(`${API_URL}/Employees`),
            apiFetch(`${API_URL}/Payroll`)
        ]);
        if (!employeeResponse.ok) throw new Error(await getApiErrorMessage(employeeResponse, 'Could not load employees.'));
        if (!payrollResponse.ok) throw new Error(await getApiErrorMessage(payrollResponse, 'Could not load payroll.'));
        globalEmployees = await employeeResponse.json();
        globalPayroll = await payrollResponse.json();
        const employeeNames = new Map(globalEmployees.map(employee => [Number(employee.employeeID), employee.fullName]));
        const employeeBody = document.getElementById('employeesTableBody');
        if (employeeBody) employeeBody.innerHTML = globalEmployees.map(employee => `
            <tr class="border-b border-slate-100"><td class="p-3 font-bold">${escapeHtml(employee.fullName || '')}</td>
            <td class="p-3">${escapeHtml(employee.jobTitle || '—')}</td><td class="p-3">${escapeHtml(employee.department || '—')}</td>
            <td class="p-3"><span class="status-badge rounded-full ${employee.isActive ? 'bg-emerald-50 text-emerald-800' : 'bg-slate-100 text-slate-700'} px-2 py-1">${employee.isActive ? 'Active' : 'Inactive'}</span></td></tr>`).join('') ||
            '<tr><td colspan="4" class="p-5 text-center text-slate-500">No employees found.</td></tr>';
        const payrollBody = document.getElementById('payrollTableBody');
        if (payrollBody) payrollBody.innerHTML = globalPayroll.map(payroll => `
            <tr class="border-b border-slate-100"><td class="p-3 font-bold">${escapeHtml(employeeNames.get(Number(payroll.employeeID)) || `#${payroll.employeeID}`)}</td>
            <td class="p-3">${payroll.paymentDate ? new Date(payroll.paymentDate).toLocaleDateString('en-US') : '—'}</td>
            <td class="p-3 font-mono font-bold text-teal-800" dir="ltr">${formatCurrency(payroll.netSalary)}</td>
            <td class="p-3"><span class="status-badge rounded-full ${payroll.status === 'Paid' ? 'bg-emerald-50 text-emerald-800' : 'bg-amber-50 text-amber-800'} px-2 py-1">${escapeHtml(payroll.status || '—')}</span></td></tr>`).join('') ||
            '<tr><td colspan="4" class="p-5 text-center text-slate-500">No payroll records found.</td></tr>';
        if (status) status.textContent = `Loaded ${globalEmployees.length} employees and ${globalPayroll.length} payroll records.`;
    } catch (error) {
        if (status) status.textContent = error.message || 'Could not load HR data.';
        showToast(error.message || 'Could not load HR data.', 'error');
    }
}

async function loadFinanceData() {
    if (currentUserRole !== 'Admin' && currentUserRole !== 'Accountant') return;
    try {
        const res = await apiFetch(`${API_URL}/Finance/Entries`);
        if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل القيود اليومية.'));
        globalJournalEntries = await res.json();
        renderJournalEntries(globalJournalEntries);

        if (currentUserRole === 'Admin') {
            const sumRes = await apiFetch(`${API_URL}/Finance/Summary`);
            if (!sumRes.ok) throw new Error(await getApiErrorMessage(sumRes, 'تعذر تحميل الملخص المالي.'));
            const sum = await sumRes.json();
            document.getElementById('financeTotalRevenue')?.replaceChildren(document.createTextNode(formatCurrency(sum.totalSalesRevenue)));
            document.getElementById('financeTotalPurchases')?.replaceChildren(document.createTextNode(formatCurrency(sum.totalPurchaseCosts)));
            document.getElementById('financeTotalExpenses')?.replaceChildren(document.createTextNode(formatCurrency(sum.generalExpenses)));
            document.getElementById('financeNetProfit')?.replaceChildren(document.createTextNode(formatCurrency(sum.netProfit)));
            const margin = document.getElementById('financeMarginPercent');
            if (margin) margin.innerText = `${sum.profitMarginPercent}%`;
            renderFinanceCharts(sum);
        }
    } catch (error) {
        console.error(error);
        showToast(error.message || 'تعذر تحميل البيانات المالية.', 'error');
    }
}

function renderJournalEntries(list) {
    const tbody = document.getElementById('journalTableBody');
    if (!tbody) return;
    const paged = paginate(list, 'journal');
    if (!paged || paged.length === 0) {
        tbody.innerHTML = `<tr><td colspan="8" class="p-8 text-center text-slate-500 font-semibold">لا توجد قيود مسجلة</td></tr>`;
    } else {
        tbody.innerHTML = paged.map(j => `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40">
                <td class="p-3 font-mono font-bold text-slate-400">#${j.entryID}</td>
                <td class="p-3 font-mono font-bold text-indigo-400">${j.entryNumber || j.referenceNumber || '-'}</td>
                <td class="p-3 text-slate-400 text-xs font-mono">${j.transactionDate ? j.transactionDate.slice(0, 10) : '-'}</td>
                <td class="p-3 text-white font-bold">${j.description}</td>
                <td class="p-3"><span class="px-2 py-0.5 rounded text-[10px] bg-slate-800 text-slate-300 font-bold">${j.type}</span></td>
                <td class="p-3 font-mono font-black text-emerald-400" dir="ltr">${formatCurrency(j.amount)}</td>
                <td class="p-3"><span class="px-2 py-0.5 rounded text-[10px] font-bold ${j.status === 'Reversed' ? 'bg-rose-500/20 text-rose-400' : 'bg-emerald-500/20 text-emerald-400'}">${j.status || 'Posted'}</span></td>
                <td class="p-3 text-center">
                    <button type="button" onclick="viewVoucherDetails(${j.entryID})" class="bg-indigo-500/10 text-indigo-400 hover:bg-indigo-500/20 border border-indigo-500/20 px-2.5 py-1 rounded-lg text-xs font-bold" title="عرض أطراف القيد"><i class="fa-solid fa-list-check mr-1"></i> التفاصيل</button>
                </td>
            </tr>`).join('');
    }
    renderPaginationControls('journalPagination', list, 'journal', 'changeJournalPage');
}

function changeJournalPage(p) { pageState.journal.current = p; renderJournalEntries(globalJournalEntries); }

function renderFinanceCharts(data) {
    const canvas = document.getElementById('financeTrendChart');
    if (canvas && data.monthlyTrends) {
        if (financeTrendChartInst) financeTrendChartInst.destroy();
        financeTrendChartInst = new Chart(canvas.getContext('2d'), {
            type: 'line',
            data: {
                labels: data.monthlyTrends.map(t => t.month),
                datasets: [
                    { label: 'Revenue', data: data.monthlyTrends.map(t => t.revenue), borderColor: '#38bdf8', backgroundColor: 'rgba(56,189,248,.12)', fill: true, tension: .35 },
                    { label: 'المشتريات والتكاليف', data: data.monthlyTrends.map(t => t.purchases), borderColor: '#f59e0b', backgroundColor: 'rgba(245,158,11,.08)', fill: false, tension: .35 },
                    { label: 'Expenses', data: data.monthlyTrends.map(t => t.expenses), borderColor: '#2dd4bf', backgroundColor: 'rgba(45,212,191,.08)', fill: false, tension: .35 }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                interaction: { intersect: false, mode: 'index' },
                plugins: { legend: { position: 'bottom', labels: { color: '#cbd5e1', font: { family: 'Inter' } } } },
                scales: {
                    x: { ticks: { color: '#94a3b8', font: { family: 'Inter' } }, grid: { display: false } },
                    y: { ticks: { color: '#94a3b8', callback: value => Number(value).toLocaleString('en-US') }, grid: { color: '#263449' } }
                }
            }
        });
    }
}

async function loadAuditLogsTable() {
    try {
        const res = await apiFetch(`${API_URL}/AuditLogs?limit=100`);
        if (!res.ok) throw new Error(await getApiErrorMessage(res, 'Could not load the audit trail.'));
        globalAuditLogs = await res.json();
        const tbody = document.getElementById('auditTableBody');
        if (!tbody) return;
        tbody.innerHTML = globalAuditLogs.map(l => `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40 text-xs">
                <td class="p-3 font-mono text-slate-500">#${l.logID}</td>
                <td class="p-3"><span class="px-2 py-0.5 rounded text-[10px] font-bold bg-indigo-500/20 text-indigo-300 font-mono">${l.action}</span></td>
                <td class="p-3 font-bold text-white font-mono">${l.entityName} (#${l.entityID})</td>
                <td class="p-3 text-slate-400 font-mono">${new Date(l.timestamp).toLocaleString('en-US')}</td>
                <td class="p-3 text-purple-400 font-bold">${l.performedBy}</td>
                <td class="p-3 text-slate-300">${l.details || '-'}</td>
            </tr>`).join('');
    } catch (error) {
        const tbody = document.getElementById('auditTableBody');
        if (tbody) tbody.innerHTML = `<tr><td colspan="6" class="p-5 text-center text-rose-300">${escapeHtml(error.message || 'Could not load the audit trail.')}</td></tr>`;
        showToast(error.message || 'Could not load the audit trail.', 'error');
    }
}

async function loadSettings() {
    try {
        const res = await apiFetch(`${API_URL}/Settings`);
        if (res.ok) {
            const data = await res.json();
            if (data && data.companyName) {
                globalSettings = { ...data, companyName: currentTenant?.name || data.companyName };
            }

            const fields = {
                setCompanyName: globalSettings.companyName,
                setCurrencySymbol: globalSettings.currencySymbol,
                setTaxNumber: globalSettings.taxNumber,
                setCommercialRegister: globalSettings.commercialRegister,
                setPhone: globalSettings.phone,
                setEmail: globalSettings.email,
                setAddress: globalSettings.address,
                setLogoUrl: globalSettings.companyLogoUrl
            };
            Object.entries(fields).forEach(([id, value]) => {
                const el = document.getElementById(id);
                if (el && value !== undefined && value !== null) el.value = value;
            });

            applyTenantBranding();
        }
    } catch (e) {
        console.error(e);
    }
}

async function handleSettingsSubmit(event) {
    event.preventDefault();
    const payload = {
        companyName: document.getElementById('setCompanyName').value.trim(),
        currencySymbol: document.getElementById('setCurrencySymbol').value.trim(),
        taxNumber: document.getElementById('setTaxNumber').value.trim(),
        commercialRegister: document.getElementById('setCommercialRegister').value.trim(),
        phone: document.getElementById('setPhone').value.trim(),
        email: document.getElementById('setEmail').value.trim(),
        address: document.getElementById('setAddress').value.trim(),
        companyLogoUrl: document.getElementById('setLogoUrl').value.trim()
    };
    try {
        const res = await apiFetch(`${API_URL}/Settings`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            throw new Error(err.message || 'تعذر حفظ الإعدادات');
        }
        globalSettings = { ...globalSettings, ...payload };
        await loadTenantProfile();
        globalSettings.companyName = currentTenant?.name || globalSettings.companyName;
        globalSettings.currencySymbol = { KWD: 'د.ك', SAR: 'ر.س', EGP: 'ج.م' }[currentTenant?.currencyCode] || currentTenant?.currencyCode || globalSettings.currencySymbol;
        showToast('تم حفظ الإعدادات بنجاح', 'success');
    } catch (error) {
        showToast(error.message, 'error');
    }
}

async function loadDashboardData() {
    const requests = [
        loadSettings(),
        loadProductsTable(),
        loadCustomersTable(),
        loadInvoicesTable(),
        loadDashboardKpis()
    ];
    if (['Admin', 'Accountant', 'Sales', 'Warehouse'].includes(currentUserRole)) requests.push(loadWarehousesTable());
    if (currentUserRole === 'Admin' || currentUserRole === 'Accountant') requests.push(loadCostCenters());
    if (currentUserRole === 'Admin' || currentUserRole === 'Accountant') requests.push(loadFinanceData());
    if (currentUserRole === 'Admin' || currentUserRole === 'Accountant') requests.push(loadDashboardBranchPerformance());
    await Promise.all(requests);
    if (currentUserRole === 'Admin' || currentUserRole === 'Accountant') await loadDashboardTrendForecast();
    renderDashboardInvoiceHealth(globalInvoices);
    renderDashboardRecentInvoices(globalInvoices);
}

async function loadDashboardTrendForecast() {
    try {
        const response = await apiFetch(`${API_URL}/Finance/Forecast?historyMonths=6&forecastMonths=1`);
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not load performance trends.'));
        const data = await response.json();
        const historical = data.historical || [];
        const forecast = data.forecast || [];
        const status = document.getElementById('dashboardForecastStatus');
        if (status) {
            status.textContent = data.method === 'NoHistory' || data.observedMonths < 3
                ? `Limited historical data (${data.observedMonths || 0} month${data.observedMonths === 1 ? '' : 's'} observed) — forecast is indicative only.`
                : `${data.method === 'LinearTrend' ? 'Linear trend' : 'Historical average'} based on ${data.observedMonths} observed months.`;
        }
        const values = field => historical.map(item => Number(item[field]) || 0);
        const labels = [...historical, ...forecast].map(item => item.month);
        const gap = Array(forecast.length).fill(null);
        const future = field => [...Array(Math.max(0, historical.length - 1)).fill(null), historical.length ? values(field)[historical.length - 1] : null, ...forecast.map(item => Number(item[field]) || 0)];
        const ctx = document.getElementById('financeTrendChart')?.getContext('2d');
        if (ctx && typeof Chart !== 'undefined') {
            if (financeTrendChartInst) financeTrendChartInst.destroy();
            financeTrendChartInst = new Chart(ctx, {
                type: 'line',
                data: {
                    labels,
                    datasets: [
                        { label: 'Actual Revenue', data: [...values('revenue'), ...gap], borderColor: '#38bdf8', backgroundColor: 'rgba(56,189,248,.1)', fill: true, tension: .35 },
                        { label: 'Actual Expenses', data: [...values('expenses'), ...gap], borderColor: '#2dd4bf', backgroundColor: 'rgba(45,212,191,.08)', fill: false, tension: .35 },
                        { label: 'Actual Net Profit', data: [...values('netProfit'), ...gap], borderColor: '#a78bfa', backgroundColor: 'transparent', fill: false, tension: .35 },
                        { label: 'Forecast Revenue', data: future('revenue'), borderColor: '#38bdf8', borderDash: [5, 5], pointRadius: 2, tension: .35 },
                        { label: 'Forecast Expenses', data: future('expenses'), borderColor: '#2dd4bf', borderDash: [5, 5], pointRadius: 2, tension: .35 },
                        { label: 'Forecast Net Profit', data: future('netProfit'), borderColor: '#a78bfa', borderDash: [5, 5], pointRadius: 2, tension: .35 }
                    ]
                },
                options: {
                    responsive: true, maintainAspectRatio: false, interaction: { intersect: false, mode: 'index' },
                    plugins: { legend: { position: 'bottom', labels: { color: '#cbd5e1', font: { family: 'Inter', size: 10 } } } },
                    scales: {
                        x: { ticks: { color: '#94a3b8', font: { family: 'Inter' } }, grid: { display: false } },
                        y: { ticks: { color: '#94a3b8', callback: value => Number(value).toLocaleString('en-US') }, grid: { color: '#263449' } }
                    }
                }
            });
        }

        const sparkMetrics = [
            ['Revenue', historical.map(item => Number(item.revenue) || 0), '#0284c7'],
            ['Profit', historical.map(item => Number(item.netProfit) || 0), '#4f46e5'],
            ['Margin', historical.map(item => Number(item.revenue) > 0 ? (Number(item.netProfit) / Number(item.revenue)) * 100 : 0), '#0d9488']
        ];
        sparkMetrics.forEach(([key, series, color]) => {
            renderDashboardSparkline(`spark${key}`, series, color);
            const delta = document.getElementById(`delta${key}`);
            if (delta && series.length >= 2 && series[series.length - 2] !== 0) {
                const change = ((series[series.length - 1] - series[series.length - 2]) / Math.abs(series[series.length - 2])) * 100;
                delta.textContent = `${change >= 0 ? '+' : ''}${change.toFixed(1)}%`;
            } else if (delta) {
                delta.textContent = data.observedMonths < 2 ? 'Limited data' : '—';
            }
        });
        const vatDelta = document.getElementById('deltaVat');
        if (vatDelta) vatDelta.textContent = 'Insufficient history';
        if (data.method === 'NoHistory' || data.observedMonths < 3) {
            const mixStatus = document.getElementById('dashboardMixStatus');
            if (mixStatus) mixStatus.textContent = 'Not enough historical data for a reliable financial breakdown.';
        } else {
            renderDashboardFinancialMix(historical);
        }
    } catch (error) {
        console.error(error);
        showToast(error.message || 'Could not load performance trends.', 'error');
    }
}

function renderDashboardFinancialMix(historical) {
    const canvas = document.getElementById('financeBreakdownChart');
    const observed = historical.filter(item => Number(item.revenue) !== 0 || Number(item.expenses) !== 0);
    const latest = observed[observed.length - 1];
    const status = document.getElementById('dashboardMixStatus');
    if (!canvas || typeof Chart === 'undefined') return;
    if (!latest) {
        if (status) status.textContent = 'No historical data is available for revenue and expense breakdown.';
        if (financeBreakdownChartInst) financeBreakdownChartInst.destroy();
        return;
    }
    if (status) status.textContent = `Period: ${latest.month} — actuals, not a budget or health score.`;
    if (financeBreakdownChartInst) financeBreakdownChartInst.destroy();
    financeBreakdownChartInst = new Chart(canvas.getContext('2d'), {
        type: 'doughnut',
        data: {
            labels: ['Revenue', 'Expenses'],
            datasets: [{ data: [Math.max(0, Number(latest.revenue) || 0), Math.max(0, Number(latest.expenses) || 0)], backgroundColor: ['#38bdf8', '#2dd4bf'], borderColor: '#111827', borderWidth: 3 }]
        },
        options: {
            responsive: true, maintainAspectRatio: false, cutout: '68%',
            plugins: { legend: { position: 'bottom', labels: { color: '#cbd5e1', font: { family: 'Inter' } } } }
        }
    });
}

function renderDashboardRecentInvoices(invoices) {
    const tbody = document.getElementById('dashboardRecentInvoices');
    if (!tbody) return;
    const latest = [...invoices].sort((a, b) => new Date(b.issueDate || 0) - new Date(a.issueDate || 0)).slice(0, 6);
    if (!latest.length) {
        tbody.innerHTML = '<tr><td colspan="6" class="p-5 text-center text-slate-500">No invoices in the selected scope.</td></tr>';
        return;
    }
    const statusLabels = {
        Paid: 'Paid', 'Partially Paid': 'Partially Paid', Issued: 'Issued',
        Draft: 'Draft', Pending: 'Pending', Overdue: 'Overdue',
        'Voided/Returned': 'Voided / Returned', Returned: 'Returned'
    };
    tbody.innerHTML = latest.map(invoice => {
        const total = Math.max(0, Number(invoice.grandTotal) || 0);
        const paid = Math.min(total, Math.max(0, Number(invoice.paidAmount) || 0));
        const percent = total > 0 ? Math.round((paid / total) * 100) : 0;
        const overdue = Number(invoice.remainingBalance) > 0 && invoice.dueDate && new Date(invoice.dueDate) < new Date();
        const status = overdue ? 'Overdue' : (invoice.status || 'Draft');
        const color = status === 'Paid' ? 'bg-emerald-50 text-emerald-800' :
            status === 'Overdue' ? 'bg-rose-50 text-rose-800' :
                status === 'Draft' || status === 'Pending' ? 'bg-amber-50 text-amber-800' : 'bg-sky-50 text-sky-800';
        return `<tr class="border-b border-slate-100">
            <td class="p-3 font-mono font-bold">${escapeHtml(invoice.invoiceNumber || `#${invoice.invoiceID}`)}</td>
            <td class="p-3">${escapeHtml(invoice.customerName || invoice.customer?.customerName || '—')}</td>
            <td class="p-3">${invoice.issueDate ? new Date(invoice.issueDate).toLocaleDateString('en-US') : '—'}</td>
            <td class="p-3 font-mono" dir="ltr">${formatCurrency(total)}</td>
            <td class="p-3"><div class="flex items-center gap-2"><div class="h-1.5 w-16 overflow-hidden rounded-full bg-slate-200"><div class="h-full rounded-full bg-teal-600" style="width:${percent}%"></div></div><span class="font-mono">${percent}%</span></div></td>
            <td class="p-3"><span class="status-badge rounded-full px-2 py-1 ${color}">${escapeHtml(statusLabels[status] || status)}</span></td>
        </tr>`;
    }).join('');
}

function renderDashboardSparkline(canvasId, values, color) {
    const canvas = document.getElementById(canvasId);
    if (!canvas || !values.length) return;
    const context = canvas.getContext('2d');
    const width = canvas.width = Math.max(100, canvas.clientWidth * 2);
    const height = canvas.height = Math.max(36, canvas.clientHeight * 2);
    const min = Math.min(...values);
    const max = Math.max(...values);
    const range = max - min || 1;
    context.clearRect(0, 0, width, height);
    context.beginPath();
    values.forEach((value, index) => {
        const x = values.length === 1 ? width / 2 : (index / (values.length - 1)) * (width - 4) + 2;
        const y = height - 3 - ((value - min) / range) * (height - 6);
        if (index === 0) context.moveTo(x, y); else context.lineTo(x, y);
    });
    context.strokeStyle = color;
    context.lineWidth = 3;
    context.lineCap = 'round';
    context.lineJoin = 'round';
    context.stroke();
}

async function loadDashboardBranchPerformance() {
    const canvas = document.getElementById('branchPerformanceChart');
    if (!canvas || typeof Chart === 'undefined') return;
    const branches = currentBranchId
        ? globalBranches.filter(branch => Number(branch.branchID) === Number(currentBranchId))
        : globalBranches.slice(0, 8);
    if (!branches.length) return;
    try {
        const results = await Promise.all(branches.map(async branch => {
            const response = await apiFetch(`${API_URL}/Dashboard/kpis?branchId=${encodeURIComponent(branch.branchID)}`);
                if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not load a branch performance summary.'));
            return { branch, ...(await response.json()) };
        }));
        if (branchPerformanceChartInst) branchPerformanceChartInst.destroy();
        branchPerformanceChartInst = new Chart(canvas.getContext('2d'), {
            type: 'bar',
            data: {
                labels: results.map(item => item.branch.code),
                datasets: [
                    { label: 'Sales', data: results.map(item => Number(item.totalRevenueBase) || 0), backgroundColor: '#0284c7', borderRadius: 5 },
                    { label: 'Gross Profit', data: results.map(item => Number(item.netGrossProfit) || 0), backgroundColor: '#0d9488', borderRadius: 5 }
                ]
            },
            options: {
                responsive: true, maintainAspectRatio: false,
                plugins: { legend: { position: 'bottom', labels: { color: '#cbd5e1', font: { family: 'Inter', size: 10 } } } },
                scales: { x: { ticks: { color: '#94a3b8' }, grid: { display: false } }, y: { ticks: { color: '#94a3b8' }, grid: { color: '#263449' } } }
            }
        });
    } catch (error) {
        console.error(error);
        showToast(error.message || 'Could not load the branch comparison.', 'error');
    }
}

async function loadDashboardKpis() {
    try {
        const response = await apiFetch(`${API_URL}/Dashboard/kpis`);
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not load performance indicators.'));
        const data = await response.json();
        const setText = (id, value) => {
            const element = document.getElementById(id);
            if (element && value !== undefined && value !== null) element.textContent = value;
        };
        setText('kpiTotalRevenueBase', formatCurrency(data.totalRevenueBase));
        setText('kpiNetGrossProfit', data.netGrossProfit === null ? '—' : formatCurrency(data.netGrossProfit));
        setText('kpiProfitMarginPct', data.profitMarginPercent === null ? '—' : `${Number(data.profitMarginPercent).toFixed(2)}%`);
        setText('kpiVatCollected', formatCurrency(data.vatCollected));
        setText('kpiInvoicesSubtext', `${Number(data.activeInvoicesCount) || 0} active invoices`);
        setText('invStatsCount', `${Number(data.activeInvoicesCount) || 0} invoices • ${Number(data.salesOrdersCount) || 0} sales orders`);

        const currencyBody = document.getElementById('dashboardCurrencyBreakdown');
        if (currencyBody) {
            currencyBody.innerHTML = (data.salesByCurrency || []).map(item => `
                <tr class="border-b border-slate-100">
                    <td class="p-2.5 font-mono font-bold">${escapeHtml(item.currencyCode)}</td>
                    <td class="p-2.5">${Number(item.invoicesCount) || 0}</td>
                    <td class="p-2.5 font-mono" dir="ltr">${formatCurrency(item.originalTotal)}</td>
                    <td class="p-2.5 font-mono" dir="ltr">${formatCurrency(item.vatTotal)}</td>
                    <td class="p-2.5 font-mono font-bold text-sky-700" dir="ltr">${formatCurrency(item.baseCurrencyTotal)}</td>
                </tr>`).join('') || '<tr><td colspan="5" class="p-5 text-center text-slate-500">No sales in the selected scope.</td></tr>';
        }

        const salesmenBody = document.getElementById('dashboardTopSalesmen');
        if (salesmenBody) {
            salesmenBody.innerHTML = (data.topSalesmen || []).map((item, index) => `
                <tr class="border-b border-slate-100">
                    <td class="p-2.5 font-mono text-slate-500">${index + 1}</td>
                    <td class="p-2.5 font-bold">${escapeHtml(item.salesmanName || 'غير محدد')}</td>
                    <td class="p-2.5">${Number(item.invoicesCount) || 0}</td>
                    <td class="p-2.5 font-mono font-bold text-sky-700" dir="ltr">${formatCurrency(item.totalSalesBase)}</td>
                    ${data.canViewMargins ? `<td class="p-2.5 font-mono text-teal-700" dir="ltr">${formatCurrency(item.totalProfitBase)}</td>` : ''}
                </tr>`).join('') || '<tr><td colspan="5" class="p-5 text-center text-slate-500">لا توجد بيانات مندوبي مبيعات.</td></tr>';
        }

        const stockAlerts = document.getElementById('dashboardLowStockAlerts');
        if (stockAlerts) {
            stockAlerts.innerHTML = (data.lowStockAlerts || []).slice(0, 6).map(item => `
                <div class="flex items-center justify-between gap-3 p-2.5 rounded-lg bg-amber-50 border border-amber-100">
                    <span class="font-bold text-slate-700">${escapeHtml(item.productName || item.sku || '')}</span>
                    <span class="font-mono font-bold text-amber-800">${Number(item.stockQuantity) || 0} / ${Number(item.reorderLevel) || 0}</span>
                </div>`).join('') || '<div class="p-3 text-center text-slate-500">لا توجد تنبيهات مخزون منخفض.</div>';
        }
    } catch (error) {
        console.error(error);
        showToast(error.message || 'تعذر تحميل مؤشرات الأداء.', 'error');
    }
}

async function loadSalesRepPerformance() {
    const body = document.getElementById('salesRepPerformanceBody');
    if (!body) return;
    body.innerHTML = '<tr><td colspan="6" class="p-5 text-center text-slate-400">Loading sales performance…</td></tr>';
    try {
        const branchQuery = currentBranchId ? `?branchId=${encodeURIComponent(currentBranchId)}` : '';
        const response = await apiFetch(`${API_URL}/Dashboard/kpis${branchQuery}`);
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not load sales representative performance.'));
        const data = await response.json();
        const representatives = data.topSalesmen || [];
        const invoiceCount = representatives.reduce((total, rep) => total + (Number(rep.invoicesCount) || 0), 0);
        const count = document.getElementById('salesRepCount');
        const invoices = document.getElementById('salesRepInvoiceCount');
        if (count) count.textContent = String(representatives.length);
        if (invoices) invoices.textContent = String(invoiceCount);
        body.innerHTML = representatives.length ? representatives.map((rep, index) => `
            <tr class="border-b border-slate-800">
                <td class="p-3 font-mono text-slate-400">${index + 1}</td>
                <td class="p-3 font-semibold">${escapeHtml(rep.salesmanName || 'Unassigned')}</td>
                <td class="p-3">${escapeHtml(rep.role || 'Staff')}</td>
                <td class="p-3 font-mono">${Number(rep.invoicesCount) || 0}</td>
                <td class="p-3 font-mono font-bold text-sky-300">${formatCurrency(rep.totalSalesBase)}</td>
                <td class="p-3 font-mono text-teal-300" data-margin-only="true">${data.canViewMargins ? formatCurrency(rep.totalProfitBase) : 'Restricted'}</td>
            </tr>`).join('') :
            '<tr><td colspan="6" class="p-5 text-center text-slate-400">No posted sales found in the selected branch scope.</td></tr>';
        applyRolePermissions(currentUserRole);
    } catch (error) {
        body.innerHTML = `<tr><td colspan="6" class="p-5 text-center text-rose-300">${escapeHtml(error.message || 'Could not load sales performance.')}</td></tr>`;
        showToast(error.message || 'Could not load sales representative performance.', 'error');
    }
}

function renderDashboardInvoiceHealth(invoices) {
    const canvas = document.getElementById('statusChart');
    if (!canvas || typeof Chart === 'undefined') return;
    const statuses = ['Paid', 'Partially Paid', 'Issued', 'Draft', 'Overdue'];
    const counts = statuses.map(status => invoices.filter(invoice => {
        const normalized = String(invoice.status || '').toLowerCase();
        return status === 'Overdue'
            ? Number(invoice.remainingBalance) > 0 && invoice.dueDate && new Date(invoice.dueDate) < new Date()
            : normalized === status.toLowerCase();
    }).length);
    if (statusChartInst) statusChartInst.destroy();
    statusChartInst = new Chart(canvas.getContext('2d'), {
        type: 'doughnut',
        data: {
            labels: ['Paid', 'Partially Paid', 'Due', 'Draft', 'Overdue'],
            datasets: [{ data: counts, backgroundColor: ['#2dd4bf', '#38bdf8', '#fbbf24', '#64748b', '#fb7185'], borderColor: '#111827', borderWidth: 3 }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { legend: { position: 'bottom', labels: { color: '#cbd5e1', font: { family: 'Inter' } } } },
            cutout: '68%'
        }
    });
}

const importCsvTemplates = {
    Products: {
        headers: ['sku', 'productName', 'unitPrice', 'costPrice', 'retailPrice', 'wholesalePrice', 'specialPrice', 'reorderLevel'],
        sample: ['SKU-EXAMPLE', 'منتج تجريبي', '10.000', '6.000', '10.000', '8.000', '9.000', '5']
    },
    ProductPrices: {
        headers: ['productID', 'customerID', 'branchID', 'priceTier', 'currencyCode', 'unitPrice', 'isActive'],
        sample: ['1', '', '', 'Retail', 'KWD', '10.000', 'true']
    },
    StockMovements: {
        headers: ['productID', 'movementType', 'sourceWarehouseID', 'destinationWarehouseID', 'quantity', 'reference', 'reason', 'createdAt'],
        sample: ['1', 'StockIn', '', '1', '10', 'OPENING-001', 'رصيد افتتاحي', '2026-01-01']
    },
    Invoices: {
        headers: ['invoiceNumber', 'documentType', 'customerID', 'warehouseID', 'issueDate', 'dueDate', 'paymentTerms', 'currencyCode', 'exchangeRate', 'taxRate', 'paidAmount', 'productID', 'quantity', 'unitPrice', 'discountRate', 'priceTierUsed', 'itemDescription'],
        sample: ['INV-EXAMPLE', 'Invoice', '1', '1', '2026-01-01', '2026-01-31', 'Cash', 'KWD', '1', '0', '0', '1', '1', '10.000', '0', 'Retail', 'بند تجريبي']
    }
};

function initializeImportCenter() {
    const branchSelect = document.getElementById('importBranchId');
    if (branchSelect && globalBranches.length) {
        const selectedBranch = currentBranchId ? String(currentBranchId) : '';
        branchSelect.innerHTML = '<option value="">اختر الفرع</option>' + globalBranches
            .map(branch => `<option value="${branch.branchID}">${escapeHtml(branch.code)} - ${escapeHtml(branch.nameEn || branch.nameAr)}</option>`)
            .join('');
        branchSelect.value = selectedBranch;
    }
    updateImportHelp();
    loadImportWarehouses();
}

async function loadImportWarehouses() {
    const warehouseSelect = document.getElementById('importWarehouseId');
    if (!warehouseSelect) return;
    const previous = warehouseSelect.value;
    warehouseSelect.innerHTML = '<option value="">جارٍ تحميل المستودعات...</option>';
    try {
        const response = await apiFetch(`${API_URL}/Warehouses`, { includeBranchContext: false });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر تحميل المستودعات.'));
        const branchId = Number(document.getElementById('importBranchId')?.value || 0);
        const warehouses = await response.json();
        const filtered = warehouses.filter(warehouse => !branchId || Number(warehouse.branchID) === branchId);
        warehouseSelect.innerHTML = '<option value="">اختر المستودع</option>' + filtered.map(warehouse =>
            `<option value="${warehouse.warehouseID}">${escapeHtml(warehouse.warehouseName)}</option>`).join('');
        if (filtered.some(warehouse => String(warehouse.warehouseID) === previous)) warehouseSelect.value = previous;
    } catch (error) {
        warehouseSelect.innerHTML = '<option value="">تعذر تحميل المستودعات</option>';
        setStatusMessage('importStatus', error.message, true);
    }
}

function updateImportHelp() {
    const entity = document.getElementById('importEntity')?.value || 'Products';
    const template = importCsvTemplates[entity];
    const help = document.getElementById('importHelp');
    if (help && template) {
        help.innerHTML = `<strong>Required columns:</strong> <span class="font-mono">${escapeHtml(template.headers.join(', '))}</span><br>
            Upload a UTF-8 CSV with a header row, or JSON as an array of records or an object containing a rows array. Common Arabic and English column aliases are supported. Repeat an invoice number across rows to group its line items. Product imports do not set opening stock; use a separate stock movement for opening quantities.`;
    }
    importPreviewPassed = false;
    const startButton = document.getElementById('btnStartDataImport');
    if (startButton) startButton.disabled = true;
}

async function generateErpTestData() {
    if (!window.confirm('This creates persistent, interconnected test records in the database. It is idempotent and will not create duplicates. Continue?')) return;
    const button = document.getElementById('btnGenerateTestData');
    const status = document.getElementById('importStatus');
    if (button) button.disabled = true;
    if (status) status.textContent = 'Generating interconnected test data. This may take a moment...';
    try {
        const response = await apiFetch(`${API_URL}/TestData/generate`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            includeBranchContext: false,
            body: JSON.stringify({ confirmation: 'GENERATE_SAMPLE_DATA' })
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not generate test data.'));
        const result = await response.json();
        const summary = result.alreadyGenerated
            ? `Test data already exists; no duplicates were created. Branch ${result.branchCode || 'NT-DEMO-01'}, products ${result.products || 0}, invoices ${result.invoices || 0}.`
            : `Test data generated. Branch ${result.branchCode}, products ${result.products}, invoices ${result.invoices}, journal entries ${result.journalEntries}.`;
        if (status) status.textContent = summary;
        showToast(summary, 'success');
        await Promise.all([
            loadBranches(),
            loadDashboardKpis(),
            loadInvoicesTable(),
            loadProductsTable(),
            loadCustomersTable(),
            loadWarehousesTable(true),
            loadStockModule()
        ]);
        initializeImportCenter();
    } catch (error) {
        if (status) status.textContent = error.message || 'Could not generate test data.';
        showToast(error.message || 'Could not generate test data.', 'error');
    } finally {
        if (button) button.disabled = false;
    }
}

async function downloadSampleStockCsv() {
    const button = document.getElementById('btnDownloadSampleData');
    if (button) button.disabled = true;
    try {
        const response = await apiFetch(`${API_URL}/TestData/sample-stock-csv?rows=500`, { includeBranchContext: false });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not download the sample movement file.'));
        const blob = await response.blob();
        const demoBranchId = response.headers.get('X-Demo-Branch-ID');
        const demoWarehouseId = response.headers.get('X-Demo-Warehouse-ID');
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = 'NewTrina_Sample_StockMovements.csv';
        link.click();
        URL.revokeObjectURL(url);
        const affectStock = document.getElementById('importAffectStock');
        if (affectStock) affectStock.checked = false;
        const entity = document.getElementById('importEntity');
        if (entity) entity.value = 'StockMovements';
        const branch = document.getElementById('importBranchId');
        if (branch && demoBranchId) branch.value = demoBranchId;
        await loadImportWarehouses();
        const warehouse = document.getElementById('importWarehouseId');
        if (warehouse && demoWarehouseId) warehouse.value = demoWarehouseId;
        updateImportHelp();
        invalidateImportPreviewForSettingsChange();
        const status = document.getElementById('importStatus');
        if (status) status.textContent = 'Downloaded 500 sample movements. Stock Movements is selected and stock effects are disabled for a safe historical preview/import.';
        showToast('Sample CSV downloaded. Review the branch and warehouse, then preview the file.', 'success');
    } catch (error) {
        showToast(error.message || 'Could not download the sample movement file.', 'error');
    } finally {
        if (button) button.disabled = false;
    }
}

function invalidateImportPreviewForSettingsChange() {
    importPreviewPassed = false;
    parsedImportRows = [];
    parsedImportRowNumbers = [];
    const startButton = document.getElementById('btnStartDataImport');
    if (startButton) startButton.disabled = true;
}

function downloadImportTemplate() {
    const entity = document.getElementById('importEntity')?.value || 'Products';
    const template = importCsvTemplates[entity];
    if (!template) return;
    const quote = value => `"${String(value ?? '').replace(/"/g, '""')}"`;
    const content = '\uFEFF' + [template.headers, template.sample].map(row => row.map(quote).join(',')).join('\r\n');
    const url = URL.createObjectURL(new Blob([content], { type: 'text/csv;charset=utf-8' }));
    const link = document.createElement('a');
    link.href = url;
    link.download = `NewTrina_${entity}_template.csv`;
    link.click();
    URL.revokeObjectURL(url);
}

function parseCsvDocument(text) {
    text = text.replace(/^\uFEFF/, '');
    const firstLine = text.split(/\r?\n/, 1)[0] || '';
    const candidates = [',', ';', '\t'];
    let delimiter = ',';
    let maxCount = -1;
    for (const candidate of candidates) {
        let count = 0;
        let inQuotes = false;
        for (let index = 0; index < firstLine.length; index++) {
            if (firstLine[index] === '"' && firstLine[index + 1] === '"') index++;
            else if (firstLine[index] === '"') inQuotes = !inQuotes;
            else if (!inQuotes && firstLine[index] === candidate) count++;
        }
        if (count > maxCount) {
            delimiter = candidate;
            maxCount = count;
        }
    }
    if (maxCount < 1) throw new Error('تعذر اكتشاف فاصل أعمدة CSV؛ استخدم فاصلة أو فاصلة منقوطة أو جدولة.');
    const rows = [];
    let row = [];
    let cell = '';
    let quoted = false;
    for (let index = 0; index < text.length; index++) {
        const char = text[index];
        if (quoted) {
            if (char === '"' && text[index + 1] === '"') {
                cell += '"';
                index++;
            } else if (char === '"') {
                quoted = false;
            } else {
                cell += char;
            }
        } else if (char === '"') {
            quoted = true;
        } else if (char === delimiter) {
            row.push(cell);
            cell = '';
        } else if (char === '\n' || char === '\r') {
            if (char === '\r' && text[index + 1] === '\n') index++;
            row.push(cell);
            if (row.some(value => value.trim() !== '')) rows.push(row);
            row = [];
            cell = '';
        } else {
            cell += char;
        }
    }
    if (quoted) throw new Error('ملف CSV يحتوي على علامة اقتباس غير مغلقة.');
    row.push(cell);
    if (row.some(value => value.trim() !== '')) rows.push(row);
    if (rows.length < 2) throw new Error('يجب أن يحتوي CSV على عناوين وصف بيانات واحد على الأقل.');
    const headers = rows[0].map(header => header.trim());
    if (headers.some(header => !header)) throw new Error('لا يجوز أن يكون عنوان عمود CSV فارغاً.');
    return rows.slice(1).map((cells, rowIndex) => {
        if (cells.length > headers.length) throw new Error(`الصف ${rowIndex + 2} يحتوي أعمدة أكثر من صف العناوين.`);
        return Object.fromEntries(headers.map((header, index) => [header, (cells[index] || '').trim()]));
    });
}

function convertImportCsvRows(entity, records) {
    const errors = [];
    const aliases = {
        sku: ['itemcode', 'productcode', 'code', 'رمز الصنف'],
        productname: ['name', 'description', 'itemname', 'اسم المنتج', 'اسم الصنف'],
        productid: ['productid', 'product_id', 'itemid', 'معرف الصنف'],
        customerid: ['customer_id', 'معرف العميل'],
        branchid: ['branch_id', 'معرف الفرع'],
        warehouseid: ['warehouse_id', 'معرف المستودع'],
        sourcewarehouseid: ['source_warehouse_id', 'مستودع المصدر'],
        destinationwarehouseid: ['destination_warehouse_id', 'مستودع الوجهة'],
        movementtype: ['movement_type', 'type', 'نوع الحركة'],
        quantity: ['qty', 'الكمية'],
        unitprice: ['unit_price', 'price', 'سعر الوحدة'],
        costprice: ['cost_price', 'تكلفة الوحدة'],
        pricetier: ['price_tier', 'فئة السعر'],
        currencycode: ['currency_code', 'العملة'],
        invoicenumber: ['invoice_number', 'رقم الفاتورة'],
        issuedate: ['issue_date', 'تاريخ الإصدار'],
        duedate: ['due_date', 'تاريخ الاستحقاق'],
        paidamount: ['paid_amount', 'المبلغ المدفوع'],
        taxrate: ['tax_rate', 'نسبة الضريبة']
    };
    records = records.map(record => {
        const normalized = { ...record };
        for (const [canonical, alternatives] of Object.entries(aliases)) {
            const existing = Object.keys(normalized).find(key => key.toLowerCase() === canonical);
            if (existing) continue;
            const alias = Object.keys(normalized).find(key => alternatives.includes(key.toLowerCase()));
            if (alias) normalized[canonical] = normalized[alias];
        }
        return normalized;
    });
    const value = (record, name) => {
        const key = Object.keys(record).find(candidate => candidate.toLowerCase() === name.toLowerCase());
        return key ? record[key] : '';
    };
    const number = (record, field, rowNumber, fallback = 0, integer = false) => {
        const raw = value(record, field);
        if (!raw) return fallback;
        const parsed = Number(raw);
        if (!Number.isFinite(parsed) || (integer && !Number.isInteger(parsed))) {
            errors.push({ rowNumber, message: `القيمة '${field}' يجب أن تكون ${integer ? 'عدداً صحيحاً' : 'رقماً'}.` });
            return fallback;
        }
        return parsed;
    };
    const text = (record, field) => value(record, field);

    if (entity === 'Products') return { rows: records.map((record, index) => ({
        sku: text(record, 'sku'), productName: text(record, 'productName'),
        unitPrice: number(record, 'unitPrice', index + 2), costPrice: number(record, 'costPrice', index + 2),
        retailPrice: number(record, 'retailPrice', index + 2), wholesalePrice: number(record, 'wholesalePrice', index + 2),
        specialPrice: number(record, 'specialPrice', index + 2), reorderLevel: number(record, 'reorderLevel', index + 2, 10, true),
        stockQuantity: 0, isActive: true
    })), errors, rowNumbers: records.map((_, index) => index + 2) };
    if (entity === 'ProductPrices') return { rows: records.map((record, index) => ({
        productID: number(record, 'productID', index + 2, 0, true),
        customerID: text(record, 'customerID') ? number(record, 'customerID', index + 2, 0, true) : null,
        branchID: text(record, 'branchID') ? number(record, 'branchID', index + 2, 0, true) : null,
        priceTier: text(record, 'priceTier') || 'Retail',
        currencyCode: text(record, 'currencyCode') || 'KWD',
        unitPrice: number(record, 'unitPrice', index + 2),
        isActive: !['false', '0', 'no'].includes(text(record, 'isActive').toLowerCase())
    })), errors, rowNumbers: records.map((_, index) => index + 2) };
    if (entity === 'StockMovements') return { rows: records.map((record, index) => ({
        productID: number(record, 'productID', index + 2, 0, true),
        movementType: text(record, 'movementType'),
        sourceWarehouseID: text(record, 'sourceWarehouseID') ? number(record, 'sourceWarehouseID', index + 2, 0, true) : null,
        destinationWarehouseID: text(record, 'destinationWarehouseID') ? number(record, 'destinationWarehouseID', index + 2, 0, true) : null,
        quantity: number(record, 'quantity', index + 2, 0, true),
        reference: text(record, 'reference'), reason: text(record, 'reason'),
        createdAt: text(record, 'createdAt') || null
    })), errors, rowNumbers: records.map((_, index) => index + 2) };
    const invoices = new Map();
    const invoiceRowNumbers = new Map();
    records.forEach((record, index) => {
        const rowNumber = index + 2;
        const invoiceNumber = text(record, 'invoiceNumber');
        if (!invoiceNumber) {
            errors.push({ rowNumber, message: 'رقم الفاتورة مطلوب لتجميع البنود.' });
            return;
        }
        let invoice = invoices.get(invoiceNumber);
        if (!invoice) {
            invoice = {
                invoiceNumber, documentType: text(record, 'documentType') || 'Invoice',
                customerID: number(record, 'customerID', rowNumber, 0, true),
                warehouseID: number(record, 'warehouseID', rowNumber, 0, true),
                issueDate: text(record, 'issueDate') || new Date().toISOString().slice(0, 10),
                dueDate: text(record, 'dueDate') || new Date().toISOString().slice(0, 10),
                paymentTerms: text(record, 'paymentTerms') || 'Cash',
                currencyCode: text(record, 'currencyCode') || 'KWD',
                exchangeRate: number(record, 'exchangeRate', rowNumber, 1),
                taxRate: number(record, 'taxRate', rowNumber),
                paidAmount: number(record, 'paidAmount', rowNumber),
                items: []
            };
            invoices.set(invoiceNumber, invoice);
            invoiceRowNumbers.set(invoiceNumber, rowNumber);
        } else if (Number(invoice.customerID) !== number(record, 'customerID', rowNumber, 0, true) ||
            Number(invoice.warehouseID) !== number(record, 'warehouseID', rowNumber, 0, true)) {
            errors.push({ rowNumber, message: `بيانات العميل أو المستودع غير متطابقة للفواتير ${invoiceNumber}.` });
        }
        invoice.items.push({
            productID: number(record, 'productID', rowNumber, 0, true),
            quantity: number(record, 'quantity', rowNumber, 0, true),
            unitPrice: number(record, 'unitPrice', rowNumber),
            discountRate: number(record, 'discountRate', rowNumber),
            priceTierUsed: text(record, 'priceTierUsed') || 'Retail',
            description: text(record, 'itemDescription')
        });
    });
    return { rows: Array.from(invoices.values()), errors, rowNumbers: Array.from(invoiceRowNumbers.values()) };
}

function renderImportResults(results) {
    const tbody = document.getElementById('importResultsBody');
    if (!tbody) return;
    tbody.innerHTML = results.length ? results.map(result => `
        <tr class="border-b border-slate-100"><td class="p-3 font-mono">${result.rowNumber}</td>
        <td class="p-3"><span class="status-badge rounded-full px-2 py-1 ${result.color || (result.success ? 'bg-emerald-50 text-emerald-800' : 'bg-rose-50 text-rose-800')}">${escapeHtml(result.label || (result.success ? 'Valid / Imported' : 'Skipped / Error'))}</span></td>
        <td class="p-3">${escapeHtml(result.message || '')}</td></tr>`).join('') :
        '<tr><td colspan="3" class="p-5 text-center text-slate-500">No results.</td></tr>';
}

async function readImportFile() {
    const file = document.getElementById('importCsvFile')?.files?.[0];
    if (!file) throw new Error('Choose a CSV or JSON file first.');
    if (file.size > 10 * 1024 * 1024) throw new Error('The file exceeds the 10 MB limit.');
    const text = await file.text();
    const entity = document.getElementById('importEntity')?.value || 'Products';
    const isJson = /\.json$/i.test(file.name) || /^[\s\uFEFF]*[\[{]/.test(text);
    let records;
    if (isJson) {
        let data;
        try { data = JSON.parse(text.replace(/^\uFEFF/, '')); }
        catch (error) { throw new Error(`Could not parse JSON: ${error.message}`); }
        records = Array.isArray(data) ? data : data?.rows;
        if (!Array.isArray(records) || !records.every(record => record && typeof record === 'object' && !Array.isArray(record))) {
            throw new Error('JSON must contain an array of objects or an object with a rows array.');
        }
        parsedImportRows = records;
        parsedImportRowNumbers = records.map((_, index) => index + 2);
        return { entity, records, conversionErrors: [] };
    } else {
        records = parseCsvDocument(text);
    }
    const converted = convertImportCsvRows(entity, records);
    parsedImportRows = converted.rows;
    parsedImportRowNumbers = converted.rowNumbers;
    return { entity, records, conversionErrors: converted.errors };
}

async function previewDataImport() {
    const status = document.getElementById('importStatus');
    const button = document.querySelector('button[onclick="previewDataImport()"]');
    if (button) button.disabled = true;
    importPreviewPassed = false;
    const startButton = document.getElementById('btnStartDataImport');
    if (startButton) startButton.disabled = true;
    try {
        const { entity, conversionErrors } = await readImportFile();
        if (conversionErrors.length) {
            const validRows = parsedImportRows.map((_, index) => ({
                rowNumber: parsedImportRowNumbers[index],
                success: true,
                label: 'Preview not run',
                color: 'bg-sky-50 text-sky-800',
                message: 'This row was not validated because other file errors were found.'
            }));
            renderImportResults([...validRows, ...conversionErrors].sort((a, b) => a.rowNumber - b.rowNumber));
            const startButton = document.getElementById('btnStartDataImport');
            if (startButton) startButton.disabled = true;
            throw new Error(`Could not parse ${conversionErrors.length} values. Readable rows were retained; review the errors and correct the file before importing.`);
        }
        const branchID = Number(document.getElementById('importBranchId')?.value || 0) || null;
        const warehouseID = Number(document.getElementById('importWarehouseId')?.value || 0) || null;
        const batchSize = Number(document.getElementById('importBatchSize')?.value || 50);
        if (batchSize < 1 || batchSize > 100 || !Number.isInteger(batchSize)) throw new Error('Batch size must be a whole number from 1 to 100.');
        if (['Invoices', 'StockMovements'].includes(entity) && !warehouseID) throw new Error('Select a target warehouse before previewing.');
        const sampleSize = Math.min(batchSize, 100, parsedImportRows.length);
        const response = await apiFetch(`${API_URL}/DataImports/preview`, {
            method: 'POST', headers: { 'Content-Type': 'application/json' },
            includeBranchContext: false,
            body: JSON.stringify({
                entity,
                rows: parsedImportRows.slice(0, sampleSize),
                branchID,
                warehouseID,
                batchSize: sampleSize,
                affectStock: !!document.getElementById('importAffectStock')?.checked
            })
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'Could not preview the file.'));
        const preview = await response.json();
        const results = (preview.rows || []).map(result => ({
            ...result,
            rowNumber: parsedImportRowNumbers[result.rowNumber - 1] ?? result.rowNumber + 1
        }));
        renderImportResults(results);
        importPreviewPassed = parsedImportRows.length > 0;
        if (startButton) startButton.disabled = !importPreviewPassed;
        if (status) status.textContent = `Previewed the first ${sampleSize} of ${parsedImportRows.length} rows: ${preview.valid} valid, ${preview.invalid} needing review. The queued job validates every row.`;
    } catch (error) {
        if (status) status.textContent = error.message || 'Could not preview the file.';
        showToast(error.message || 'Could not preview the file.', 'error');
    } finally {
        if (button) button.disabled = false;
    }
}

async function startDataImport() {
    if (!importPreviewPassed || !parsedImportRows.length) {
        showToast('Preview and validate the file before importing.', 'error');
        return;
    }
    const startButton = document.getElementById('btnStartDataImport');
    const progress = document.getElementById('importProgress');
    const status = document.getElementById('importStatus');
    const batchSize = Number(document.getElementById('importBatchSize')?.value || 50);
    const entity = document.getElementById('importEntity')?.value || 'Products';
    const branchID = Number(document.getElementById('importBranchId')?.value || 0) || null;
    const warehouseID = Number(document.getElementById('importWarehouseId')?.value || 0) || null;
    const affectStock = !!document.getElementById('importAffectStock')?.checked;
    if (!Number.isInteger(batchSize) || batchSize < 1 || batchSize > 100) {
        showToast('Batch size must be a whole number from 1 to 100.', 'error');
        return;
    }
    if (startButton) startButton.disabled = true;
    if (progress) { progress.classList.remove('hidden'); progress.value = 0; }
    try {
        const requestPrefix = JSON.stringify({ entity, branchID, warehouseID, affectStock, batchSize });
        const prefix = requestPrefix.slice(0, -1) + ',"rows":[';
        const chunks = [prefix];
        for (let offset = 0; offset < parsedImportRows.length; offset += 1000) {
            const end = Math.min(offset + 1000, parsedImportRows.length);
            chunks.push(parsedImportRows.slice(offset, end).map(row => JSON.stringify(row)).join(','));
            if (end < parsedImportRows.length) chunks.push(',');
            if (end < parsedImportRows.length) await new Promise(resolve => setTimeout(resolve, 0));
        }
        chunks.push(']}');
        const createResponse = await apiFetch(`${API_URL}/DataImports/jobs`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            includeBranchContext: false,
            body: chunks.join('')
        });
        if (!createResponse.ok) throw new Error(await getApiErrorMessage(createResponse, 'Could not queue the import job.'));
        const created = await createResponse.json();
        if (!created.id) throw new Error('The server did not return an import job identifier.');

        let job;
        do {
            await new Promise(resolve => setTimeout(resolve, 1000));
            const pollResponse = await apiFetch(`${API_URL}/DataImports/jobs/${encodeURIComponent(created.id)}?page=1&pageSize=1000`, {
                includeBranchContext: false
            });
            if (!pollResponse.ok) throw new Error(await getApiErrorMessage(pollResponse, 'Could not read import progress.'));
            const poll = await pollResponse.json();
            job = poll.job;
            if (!job) throw new Error('The server returned an invalid import job status.');
            if (progress) progress.value = job.totalRows ? Math.round((job.processedRows / job.totalRows) * 100) : 0;
            if (status) status.textContent = `Job ${created.id}: ${job.status} — ${job.processedRows}/${job.totalRows} processed, ${job.importedRows} imported, ${job.failedRows} failed.`;
            renderImportResults((poll.failedRows || []).map(row => ({
                rowNumber: parsedImportRowNumbers[row.rowNumber - 1] ?? row.rowNumber + 1,
                success: false,
                message: row.message
            })));
            if (job.status === 'Failed') throw new Error(job.errorMessage || 'The import job failed.');
        } while (job.status !== 'Completed');

        if (status) status.textContent = `Import complete: ${job.importedRows} imported, ${job.failedRows} failed out of ${job.totalRows}.${job.failedRows > 1000 ? ' Showing the first 1,000 row errors.' : ''}`;
        showToast(`Imported ${job.importedRows} of ${job.totalRows} rows.`, job.failedRows === 0 ? 'success' : 'error');
        importPreviewPassed = false;
    } catch (error) {
        if (status) status.textContent = error.message || 'Import stopped because of an error.';
        showToast(error.message || 'Import stopped because of an error.', 'error');
    } finally {
        if (startButton) startButton.disabled = true;
        if (progress) progress.classList.add('hidden');
    }
}

function exportCurrentStatementToCSV() {
    if (statementSubTab === 'tb') {
        exportTrialBalanceToCSV();
        return;
    }

    if (statementSubTab === 'is' && lastIncomeStatement) {
        const data = lastIncomeStatement;
        const rows = [];
        (data.revenues || []).forEach(r => rows.push(['Revenue', r.accountCode, r.accountName, r.amount]));
        (data.costOfGoodsSold || []).forEach(r => rows.push(['Cost of Goods Sold', r.accountCode, r.accountName, r.amount]));
        (data.operatingExpenses || []).forEach(r => rows.push(['Operating Expense', r.accountCode, r.accountName, r.amount]));
        rows.push(['Total', '', 'Net Income', data.netIncome]);
        exportToCsv('Income_Statement', ['Section', 'Account Code', 'Account Name', 'Amount'], rows);
        return;
    }

    if (statementSubTab === 'bs' && lastBalanceSheet) {
        const data = lastBalanceSheet;
        const rows = [];
        (data.assets || []).forEach(r => rows.push(['Assets', r.accountCode, r.accountName, r.amount]));
        (data.liabilities || []).forEach(r => rows.push(['Liabilities', r.accountCode, r.accountName, r.amount]));
        (data.equity || []).forEach(r => rows.push(['Equity', r.accountCode, r.accountName, r.amount]));
        rows.push(['Total', '', 'Total Assets', data.totalAssets]);
        rows.push(['Total', '', 'Total Liabilities and Equity', data.totalLiabilitiesAndEquity]);
        exportToCsv('Balance_Sheet', ['Section', 'Account Code', 'Account Name', 'Amount'], rows);
    }
}

function printFinancialStatement() {
    window.print();
}

function exportJournalEntriesToCSV() {
    const headers = ['Entry Number', 'Date', 'Description', 'Type', 'Amount', 'Status', 'Reference'];
    const rows = globalJournalEntries.map(entry => [
        entry.entryNumber || entry.entryID,
        entry.transactionDate ? String(entry.transactionDate).slice(0, 10) : '',
        entry.description,
        entry.type,
        entry.amount,
        entry.status,
        entry.referenceNumber || ''
    ]);
    exportToCsv('Journal_Ledger', headers, rows);
}

function exportAuditLogsToCSV() {
    const headers = ['#', 'Action', 'Entity', 'ID', 'Date', 'Performed By', 'Details'];
    const rows = globalAuditLogs.map(log => [
        log.logID, log.action, log.entityName, log.entityID,
        log.timestamp ? new Date(log.timestamp).toLocaleString('en-US') : '',
        log.performedBy, log.details || ''
    ]);
    exportToCsv('Audit_Log', headers, rows);
}

function printCurrentInvoice() {
    window.print();
}

function closePrintModal() {
    document.getElementById('invoicePrintModal')?.classList.add('hidden');
}

window.addEventListener('DOMContentLoaded', async () => {
    document.documentElement.lang = 'en';
    document.documentElement.dir = 'ltr';
    if (localStorage.getItem('ERP_SAAS_THEME') === 'light') {
        document.body.classList.add('saas-light');
        const themeIcon = document.getElementById('themeToggleIcon');
        if (themeIcon) themeIcon.className = 'fa-solid fa-moon';
    }
    await initializeDevDemoLogins();
    const nativeConfirm = window.confirm.bind(window);
    window.confirm = message => nativeConfirm(translateEnglishText(message));
    if (window.Chart) {
        Chart.defaults.color = '#94a3b8';
        Chart.defaults.borderColor = '#263449';
        Chart.defaults.font.family = 'Inter, Segoe UI, sans-serif';
    }
    localizeEnglishUi();
    const localizationObserver = new MutationObserver(records => {
        for (const record of records) {
            if (record.type === 'characterData' && /[\u0600-\u06ff]/.test(record.target.nodeValue || '')) {
                const translated = translateEnglishText(record.target.nodeValue);
                if (translated !== record.target.nodeValue) record.target.nodeValue = translated;
            }
            record.addedNodes?.forEach(node => {
                if (node.nodeType === Node.ELEMENT_NODE) localizeEnglishUi(node);
                else if (node.nodeType === Node.TEXT_NODE) {
                    const translated = translateEnglishText(node.nodeValue);
                    if (translated !== node.nodeValue) node.nodeValue = translated;
                }
            });
        }
    });
    localizationObserver.observe(document.body, { subtree: true, childList: true, characterData: true });
    const invalidateImportPreview = () => {
        importPreviewPassed = false;
        parsedImportRows = [];
        parsedImportRowNumbers = [];
        const startButton = document.getElementById('btnStartDataImport');
        if (startButton) startButton.disabled = true;
        const status = document.getElementById('importStatus');
        if (status) status.textContent = 'Import settings changed. Preview the file again before importing.';
    };
    ['importEntity', 'importBranchId', 'importWarehouseId', 'importBatchSize', 'importCsvFile', 'importAffectStock']
        .forEach(id => document.getElementById(id)?.addEventListener('change', invalidateImportPreview));
    await restoreSession();
});
