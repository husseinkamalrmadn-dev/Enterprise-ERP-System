// Enterprise ERP Global Application Engine
// .NET 9 & SQL Server Ultra Dark Glassmorphism Frontend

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
    const isLocal = window.location.hostname === 'localhost' || window.location.hostname === '127.0.0.1';
    const isTunnel = window.location.hostname.includes('devtunnels.ms') || window.location.hostname.includes('ngrok') || window.location.hostname.includes('trycloudflare.com') || window.location.hostname.endsWith('.loca.lt');
    const isLocalNetwork = /^192\.168\./.test(window.location.hostname) || /^10\./.test(window.location.hostname);
    if (isLocal || isTunnel || isLocalNetwork) {
        if (window.location.port === '5213' || isTunnel || isLocalNetwork) return `${window.location.origin}/api`;
        return 'http://localhost:5213/api';
    }
    return "https://enterprise-erp-api.runasp.net/api";
}

const API_URL = resolveApiBaseUrl();

// ============================================================================
// AUTHENTICATED SESSION, BRANCH CONTEXT & API TRANSPORT
// ============================================================================
const SESSION_STORAGE_KEY = 'ERP_SESSION_V1';
const BRANCH_STORAGE_KEY = 'ERP_ACTIVE_BRANCH_ID';
const ROLE_TITLES = {
    'Admin': 'مدير النظام (كامل الصلاحيات)',
    'Accountant': 'محاسب مالي (المالية والفواتير والتقارير)',
    'Sales': 'مسؤول مبيعات (العملاء والعروض والفواتير)',
    'Warehouse': 'أمين مستودع (المخازن والأصناف والتوريدات)',
    'User': 'مستخدم قياسي (قراءة محدودة)'
};

let currentUserRole = 'User';
let currentUser = null;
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

function applySession(session) {
    sessionToken = session.token;
    currentUser = session.user;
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
    if (fullNameEl) fullNameEl.textContent = currentUser?.fullName || currentUser?.username || 'مستخدم';
    if (roleEl) roleEl.textContent = currentUserRole;
    if (badge) badge.textContent = ROLE_TITLES[currentUserRole] || currentUserRole;

    applyRolePermissions(currentUserRole);
}

function clearSession(showLogin = true, message = '') {
    sessionToken = null;
    currentUser = null;
    currentUserRole = 'User';
    localStorage.removeItem(SESSION_STORAGE_KEY);
    localStorage.removeItem('ERP_USER_ROLE');

    if (showLogin) {
        showLoginScreen(message || 'يجب تسجيل الدخول للمتابعة.');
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
}

function applyRolePermissions(role) {
    document.querySelectorAll('[data-role-allowed]').forEach(el => {
        const allowed = (el.getAttribute('data-role-allowed') || '')
            .split(',')
            .map(r => r.trim())
            .filter(Boolean);
        const canShow = allowed.length === 0 || role === 'Admin' || allowed.includes(role);
        el.classList.toggle('hidden', !canShow);
    });

    const canViewMargins = role === 'Admin' || role === 'Accountant';
    document.querySelectorAll('[data-margin-only]').forEach(el => {
        el.style.display = canViewMargins ? '' : 'none';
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
        clearSession(true, 'انتهت صلاحية الجلسة أو تم إلغاؤها. يرجى تسجيل الدخول مرة أخرى.');
    }
    if (response.status === 403) {
        const error = await response.clone().json().catch(() => ({}));
        showToast(error.message || 'ليس لديك صلاحية لتنفيذ هذا الإجراء أو الوصول إلى هذا الفرع.', 'error');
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
            errorText.textContent = 'يرجى إدخال اسم المستخدم (أو البريد الإلكتروني) وكلمة المرور.';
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
        submitButton.innerHTML = '<i class="fa-solid fa-spinner fa-spin"></i><span>جارٍ تسجيل الدخول...</span>';
    }
    quickLoginButtons.forEach(button => { button.disabled = true; });

    try {
        const response = await fetch(`${API_URL}/Auth/login`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ username, password })
        });

        const data = await response.json().catch(() => ({}));
        if (!response.ok || !data.token) {
            throw new Error(data.message || 'بيانات الدخول غير صحيحة أو تعذر الاتصال بالخادم.');
        }

        applySession({
            token: data.token,
            expiresAt: data.expiresAt,
            role: data.role || data.user?.role || 'User',
            user: data.user || { username, fullName: username, role: data.role || 'User' }
        });

        if (passwordInput) passwordInput.value = '';
        showToast(`أهلاً ${currentUser?.fullName || username}`, 'success');
        await loadBranches();
        if (!sessionToken) return;
        switchSection('dashboard');
    } catch (error) {
        if (errorBox && errorText) {
            errorText.textContent = error.message || 'تعذر تسجيل الدخول. تحقق من بيانات الدخول.';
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

async function quickLogin(username, password) {
    fillDemoLogin(username, password);
    await handleLoginSubmit(null);
}

function logoutUser() {
    clearSession(false);
    showLoginScreen('تم تسجيل الخروج بنجاح.');
    const usernameInput = document.getElementById('loginUsername');
    if (usernameInput) usernameInput.value = '';
    showToast('تم تسجيل الخروج', 'success');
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
            user
        });

        await loadBranches();
        switchSection('dashboard');
    } catch {
        clearSession(false);
        showLoginScreen('انتهت صلاحية الجلسة. يرجى تسجيل الدخول مرة أخرى.');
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
            throw new Error(data.message || `تعذر تحميل الفروع (HTTP ${response.status}).`);
        }
        globalBranches = await response.json();

        const select = document.getElementById('globalBranchSelect');
        if (!select) return;

        const selected = currentBranchId;
        const allBranchesLabel = currentUserRole === 'Admin' ? 'كل الفروع' : 'كل الفروع المصرح بها';
        select.innerHTML = `<option value="">${allBranchesLabel}</option>` + globalBranches
            .map(b => `<option value="${b.branchID}">${escapeHtml(b.code)} - ${escapeHtml(b.nameAr)}</option>`)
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
        showToast(error.message || 'تعذر تحميل الفروع المصرح بها.', 'error');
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
        ? `تم تطبيق فلتر الفرع: ${branch.nameAr}`
        : currentUserRole === 'Admin' ? 'تم عرض بيانات كل الفروع' : 'تم عرض بيانات الفروع المصرح بها', 'success');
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
let financeBreakdownChartInst = null;
let forecastChartInst = null;

// Toast Notifications
let lastToastSignature = '';
let lastToastAt = 0;

function showToast(message, type = 'success') {
    const container = document.getElementById('toastContainer');
    if (!container) return;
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
    const formatted = Number.isFinite(amount)
        ? amount.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 3 })
        : '0.00';
    return `${formatted} ${currency}`;
}

async function getApiErrorMessage(response, fallback) {
    const error = await response.json().catch(() => ({}));
    return error.message || error.title || fallback;
}

function setStatusMessage(elementId, message = '', isError = false) {
    const element = document.getElementById(elementId);
    if (!element) return;
    element.textContent = message;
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
        <span>عرض ${(current - 1) * size + 1} إلى ${Math.min(current * size, total)} من أصل ${total} سجل</span>
        <div class="flex gap-1.5">
            <button type="button" onclick="${changeFnName}(${current - 1})" ${current <= 1 ? 'disabled' : ''} class="px-2.5 py-1 bg-slate-800 hover:bg-slate-700 disabled:opacity-40 rounded-lg text-xs">السابق</button>
            <span class="px-3 py-1 bg-slate-900 border border-slate-800 rounded-lg text-xs font-mono font-bold">${current} / ${totalPages}</span>
            <button type="button" onclick="${changeFnName}(${current + 1})" ${current >= totalPages ? 'disabled' : ''} class="px-2.5 py-1 bg-slate-800 hover:bg-slate-700 disabled:opacity-40 rounded-lg text-xs">التالي</button>
        </div>`;
}

// Section Switcher
function switchSection(sectionId, options = {}) {
    const activeSection = document.getElementById(`section-${sectionId}`);
    if (!activeSection) return;
    if (!isRoleAllowedForElement(activeSection)) {
        showToast('ليس لديك صلاحية لفتح هذه الوحدة.', 'error');
        return;
    }

    const sections = ['dashboard', 'sales', 'coa', 'statements', 'finance', 'customers', 'products', 'warehouses', 'stock', 'pricing', 'forecast', 'costcenters', 'audit', 'settings', 'users'];
    sections.forEach(sec => {
        const el = document.getElementById(`section-${sec}`);
        if (el) el.classList.add('hidden');
        const btn = document.getElementById(`nav-${sec}`);
        if (btn) btn.className = "w-full flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-slate-400 hover:text-white hover:bg-slate-800/60 transition-all";
    });

    activeSection.classList.remove('hidden');
    currentSection = sectionId;

    const activeBtn = document.getElementById(`nav-${sectionId}`);
    if (activeBtn) {
        activeBtn.className = "w-full flex items-center gap-3 px-3.5 py-2.5 rounded-xl font-bold transition-all bg-gradient-to-r from-indigo-600 to-blue-600 text-white shadow-lg shadow-indigo-600/25";
    }

    const crumbs = {
        dashboard: ['نظرة عامة', 'لوحة القيادة الرئيسية'],
        sales: ['المبيعات', 'الفواتير والمستندات التجارية'],
        coa: ['المحاسبة', 'دليل الحسابات'],
        statements: ['التقارير', 'القوائم المالية'],
        finance: ['المحاسبة', 'دفتر اليومية'],
        customers: ['المبيعات', 'العملاء والذمم'],
        products: ['المخزون', 'الأصناف والأسعار'],
        warehouses: ['المخزون', 'المستودعات'],
        stock: ['المخزون', 'حركات المخزون'],
        pricing: ['المخزون', 'مصفوفة الأسعار'],
        forecast: ['التقارير', 'التوقعات المالية'],
        costcenters: ['المحاسبة', 'مراكز التكلفة'],
        audit: ['الرقابة', 'سجل التدقيق'],
        settings: ['النظام', 'إعدادات المنشأة'],
        users: ['الرقابة', 'المستخدمون والصلاحيات']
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

function isRoleAllowedForElement(element) {
    const allowed = (element.getAttribute('data-role-allowed') || '')
        .split(',')
        .map(r => r.trim())
        .filter(Boolean);
    return allowed.length === 0 || currentUserRole === 'Admin' || allowed.includes(currentUserRole);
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
                    <span class="text-sm font-bold text-white">${node.accountNameAr}</span>
                    <span class="text-xs text-slate-500 font-sans hidden sm:inline">(${node.accountNameEn || '-'})</span>
                    <span class="px-2 py-0.5 rounded-full text-[10px] font-bold border ${badgeClass}">${node.accountType}</span>
                    <span class="px-2 py-0.5 rounded-full text-[10px] font-bold ${node.normalBalance === 'Debit' ? 'bg-emerald-500/10 text-emerald-400 border border-emerald-500/20' : 'bg-amber-500/10 text-amber-400 border border-amber-500/20'}">${node.normalBalance === 'Debit' ? 'طبيعة مدينة' : 'طبيعة دائنة'}</span>
                    ${!node.isPostingAllowed ? '<span class="px-1.5 py-0.5 rounded text-[9px] bg-slate-800 text-slate-400 font-bold">تجميعي</span>' : '<span class="px-1.5 py-0.5 rounded text-[9px] bg-emerald-500/20 text-emerald-300 font-bold">يقبل القيود</span>'}
                </div>
                <div class="flex items-center gap-2">
                    <button type="button" onclick="openAccountModal(null, ${node.accountID})" class="text-xs bg-indigo-500/10 text-indigo-400 hover:bg-indigo-500/20 border border-indigo-500/20 px-2 py-1 rounded-lg font-bold" title="إضافة حساب فرعي">+ فرعي</button>
                    <button type="button" onclick="openAccountModal(${node.accountID})" class="text-xs bg-slate-800 text-slate-300 hover:text-white px-2 py-1 rounded-lg font-bold">تعديل</button>
                    <button type="button" onclick="deleteAccount(${node.accountID})" class="text-xs bg-rose-500/10 text-rose-400 hover:bg-rose-500/20 border border-rose-500/20 px-2 py-1 rounded-lg font-bold">حذف</button>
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
                <td class="p-3 text-white font-bold">${a.accountNameAr}</td>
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
        globalAccounts.map(a => `<option value="${a.accountID}">${a.accountCode} - ${a.accountNameAr}</option>`).join('');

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
    setStatusMessage('statementsStatus', 'جارٍ تحميل التقرير المالي...');
    try {
        if (statementSubTab === 'tb') {
            const res = await apiFetch(`${API_URL}/Finance/TrialBalance?${params}`);
            if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل ميزان المراجعة.'));
            renderTrialBalance(await res.json());
        } else if (statementSubTab === 'is') {
            const res = await apiFetch(`${API_URL}/Finance/IncomeStatement?${params}`);
            if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل قائمة الدخل.'));
            renderIncomeStatement(await res.json());
        } else {
            const asOf = end || new Date().toISOString().slice(0, 10);
            const res = await apiFetch(`${API_URL}/Finance/BalanceSheet?asOfDate=${encodeURIComponent(asOf)}`);
            if (!res.ok) throw new Error(await getApiErrorMessage(res, 'تعذر تحميل الميزانية العمومية.'));
            renderBalanceSheet(await res.json());
        }
        setStatusMessage('statementsStatus', 'تم تحميل التقرير وفق الفترة والفرع المحددين.');
    } catch (error) {
        console.error(error);
        const label = statementSubTab === 'tb' ? 'ميزان المراجعة' : statementSubTab === 'is' ? 'قائمة الدخل' : 'الميزانية العمومية';
        setStatusMessage('statementsStatus', error.message || `تعذر تحميل ${label}.`, true);
    } finally {
        if (refreshButton) refreshButton.disabled = false;
    }
}

function renderTrialBalance(data) {
    lastTrialBalance = data;
    const tbody = document.getElementById('tbTableBody');
    if (!tbody) return;

    if (!data.accounts || data.accounts.length === 0) {
        tbody.innerHTML = `<tr><td colspan="7" class="p-8 text-center text-slate-500 font-semibold">لا توجد حركات في الفترة المحددة</td></tr>`;
    } else {
        tbody.innerHTML = data.accounts.map(a => `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40">
                <td class="p-3 font-mono font-bold text-indigo-400">${a.accountCode}</td>
                <td class="p-3 text-white font-bold">${a.accountNameAr}</td>
                <td class="p-3"><span class="px-2 py-0.5 rounded text-[10px] bg-slate-800 text-slate-400 font-bold">${a.accountType}</span></td>
                <td class="p-3 text-xs font-mono" dir="ltr">${a.openingDebit > 0 ? formatCurrency(a.openingDebit) : '-'} / ${a.openingCredit > 0 ? formatCurrency(a.openingCredit) : '-'}</td>
                <td class="p-3 text-xs font-mono text-emerald-400" dir="ltr">${a.periodDebit > 0 ? formatCurrency(a.periodDebit) : '-'}</td>
                <td class="p-3 text-xs font-mono text-amber-400" dir="ltr">${a.periodCredit > 0 ? formatCurrency(a.periodCredit) : '-'}</td>
                <td class="p-3 text-xs font-mono font-bold ${a.endingDebit > 0 ? 'text-emerald-400' : 'text-amber-400'}" dir="ltr">${a.endingDebit > 0 ? `${formatCurrency(a.endingDebit)} (مدين)` : `${formatCurrency(a.endingCredit)} (دائن)`}</td>
            </tr>`).join('');
    }

    document.getElementById('tbTotalDebit').innerText = formatCurrency(data.totalDebit);
    document.getElementById('tbTotalCredit').innerText = formatCurrency(data.totalCredit);
    const badge = document.getElementById('tbBalancedBadge');
    if (data.isBalanced) {
        badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-emerald-500/20 text-emerald-400 border border-emerald-500/30 flex items-center gap-1.5';
        badge.innerHTML = '<i class="fa-solid fa-circle-check"></i> الميزان متزن تماماً (Debit = Credit)';
    } else {
        badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-rose-500/20 text-rose-400 border border-rose-500/30 flex items-center gap-1.5';
        badge.textContent = `غير متزن (الفرق: ${formatCurrency(Math.abs(data.totalDebit - data.totalCredit))})`;
    }
}

function renderIncomeStatement(data) {
    lastIncomeStatement = data;
    document.getElementById('isTotalRevenue').innerText = formatCurrency(data.totalRevenue);
    document.getElementById('isTotalCogs').innerText = formatCurrency(data.totalCogs);
    document.getElementById('isGrossProfit').innerText = formatCurrency(data.grossProfit);
    document.getElementById('isGrossMargin').innerText = `هامش مجمل الربح: ${data.grossMarginPercent}%`;
    document.getElementById('isTotalExpenses').innerText = formatCurrency(data.totalOperatingExpenses);
    document.getElementById('isNetIncome').innerText = formatCurrency(data.netIncome);
    document.getElementById('isNetMargin').innerText = `هامش صافي الربح: ${data.netProfitMarginPercent}%`;

    const netBox = document.getElementById('isNetBox');
    if (netBox) {
        netBox.className = data.netIncome >= 0 ? "glass-card p-5 rounded-2xl border-emerald-500/30 bg-emerald-950/20" : "glass-card p-5 rounded-2xl border-rose-500/30 bg-rose-950/20";
    }

    const revList = document.getElementById('isRevenueList');
    revList.innerHTML = (data.revenues && data.revenues.length) ? data.revenues.map(r => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${r.accountCode} - ${r.accountName}</span>
            <span class="font-mono text-emerald-400 font-bold" dir="ltr">${formatCurrency(r.amount)}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">لا توجد بنود إيرادات</p>';

    const cogsList = document.getElementById('isCogsList');
    cogsList.innerHTML = (data.costOfGoodsSold && data.costOfGoodsSold.length) ? data.costOfGoodsSold.map(c => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${c.accountCode} - ${c.accountName}</span>
            <span class="font-mono text-amber-400 font-bold" dir="ltr">${formatCurrency(c.amount)}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">لا توجد تكلفة بضاعة مباعة</p>';

    const expList = document.getElementById('isExpenseList');
    expList.innerHTML = (data.operatingExpenses && data.operatingExpenses.length) ? data.operatingExpenses.map(e => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${e.accountCode} - ${e.accountName}</span>
            <span class="font-mono text-rose-400 font-bold" dir="ltr">${formatCurrency(e.amount)}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">لا توجد مصروفات تشغيلية</p>';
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
            badge.textContent = 'الميزانية متزنة (الأصول = الالتزامات + حقوق الملكية)';
        } else {
            badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-rose-50 text-rose-700 border border-rose-200';
            badge.textContent = `غير متزنة — الفرق: ${fmt(data.difference)}`;
        }
    }

    const renderItems = (containerId, items, amountClass) => {
        const container = document.getElementById(containerId);
        if (!container) return;
        if (!items || items.length === 0) {
            container.innerHTML = '<p class="text-slate-500 text-xs py-2">لا توجد بنود في هذا القسم</p>';
            return;
        }
        container.innerHTML = items.map(item => `
            <div class="flex justify-between gap-3 py-2 border-b border-slate-100 text-xs">
                <span class="text-slate-700 font-bold">${item.accountCode} - ${item.accountName}</span>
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

    if (elSales) elSales.innerText = `${totalSales.toFixed(2)} ${globalSettings.currencySymbol}`;
    if (elPaid) elPaid.innerText = `${totalPaid.toFixed(2)} ${globalSettings.currencySymbol}`;
    if (elDue) elDue.innerText = `${totalDue.toFixed(2)} ${globalSettings.currencySymbol}`;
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
                'Invoice': 'فاتورة مبيعات',
                'Quotation': 'عرض سعر',
                'SalesOrder': 'أمر بيع',
                'CreditNote': 'إشعار دائن (مرتجع)'
            };

            const statusBadges = {
                'Paid': 'bg-emerald-500/10 text-emerald-400 border border-emerald-500/20',
                'Partially Paid': 'bg-cyan-500/10 text-cyan-400 border border-cyan-500/20',
                'Issued': 'bg-blue-500/10 text-blue-400 border border-blue-500/20',
                'Draft': 'bg-slate-700 text-slate-300',
                'Voided/Returned': 'bg-rose-500/10 text-rose-400 border border-rose-500/20'
            };
            const statusLabels = {
                'Paid': 'مدفوعة بالكامل',
                'Partially Paid': 'مسددة جزئياً',
                'Issued': 'صادرة ومعتمدة',
                'Draft': 'مسودة',
                'Voided/Returned': 'مرتجعة / ملغاة'
            };

            const dateStr = i.issueDate ? new Date(i.issueDate).toISOString().slice(0, 10) : '-';

            return `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40">
                <td class="p-3 font-mono font-black text-indigo-300">#${i.invoiceID}</td>
                <td class="p-3">
                    <span class="font-mono font-bold text-white block">${i.invoiceNumber}</span>
                    ${i.referenceNumber ? `<span class="text-[10px] text-slate-500 font-mono">أصل: ${i.referenceNumber}</span>` : ''}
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
                    <span class="font-mono font-bold text-emerald-400 block">${i.grandTotal.toFixed(2)} ${globalSettings.currencySymbol}</span>
                    ${i.remainingBalance > 0 ? `<span class="text-[10px] font-mono text-amber-400">متبقي: ${i.remainingBalance.toFixed(2)}</span>` : '<span class="text-[10px] text-emerald-500 font-bold">خالص</span>'}
                </td>
                <td class="p-3">
                    <span class="px-2 py-0.5 rounded-full text-[10px] font-bold ${statusBadges[i.status] || ''}">${statusLabels[i.status] || i.status}</span>
                </td>
                <td class="p-3 text-center space-x-1 space-x-reverse whitespace-nowrap">
                    <button type="button" onclick="previewCommercialInvoice(${i.invoiceID})" class="bg-blue-500/10 text-blue-400 hover:bg-blue-500/20 border border-blue-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="معاينة وطباعة A4 / حراري"><i class="fa-solid fa-print"></i></button>
                    ${i.documentType === 'Quotation' ? `<button type="button" onclick="convertDocument(${i.invoiceID}, 'SalesOrder')" class="bg-indigo-500/10 text-indigo-400 hover:bg-indigo-500/20 border border-indigo-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="تحويل لأمر بيع"><i class="fa-solid fa-arrow-turn-right"></i> أمر بيع</button>` : ''}
                    ${i.documentType === 'SalesOrder' ? `<button type="button" onclick="convertDocument(${i.invoiceID}, 'Invoice')" class="bg-emerald-500/10 text-emerald-400 hover:bg-emerald-500/20 border border-emerald-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="تحويل لفاتورة رسمية"><i class="fa-solid fa-check-double"></i> فوترة</button>` : ''}
                    ${(i.documentType === 'Invoice' && i.remainingBalance > 0) ? `<button type="button" onclick="openPaymentModal(${i.invoiceID}, '${i.invoiceNumber}', ${i.remainingBalance})" class="bg-emerald-500/10 text-emerald-400 hover:bg-emerald-500/20 border border-emerald-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="تسجيل سداد"><i class="fa-solid fa-hand-holding-dollar"></i> سداد</button>` : ''}
                    ${(i.documentType === 'Invoice' && i.status !== 'Voided/Returned') ? `<button type="button" onclick="createReturnFromInvoice(${i.invoiceID})" class="bg-rose-500/10 text-rose-400 hover:bg-rose-500/20 border border-rose-500/20 px-2 py-1 rounded-lg text-xs font-bold" title="مرتجع مبيعات"><i class="fa-solid fa-rotate-left"></i> مرتجع</button>` : ''}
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
    await Promise.all([loadCustomersTable(), loadProductsTable(), loadWarehousesTable()]);
    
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
        currentInvoiceLines = (relatedInvoice.items || []).map(it => ({
            productId: it.productID,
            quantity: it.quantity,
            unitPrice: it.unitPrice,
            costPrice: it.costPrice,
            discountRate: it.discountRate || 0,
            discountAmount: it.discountAmount || 0,
            taxRate: it.taxRate || 14
        }));
    } else {
        document.getElementById('cinvRefNumber').value = '';
        document.getElementById('cinvRelatedId').value = '';
        currentInvoiceLines = [
            { productId: globalProducts[0]?.productID || '', quantity: 1, unitPrice: globalProducts[0]?.unitPrice || 0, costPrice: globalProducts[0]?.costPrice || 0, discountRate: 0, discountAmount: 0, taxRate: 14 }
        ];
    }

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
        const lineTax = lineTaxable * ((line.taxRate || 14) / 100);
        const lineTotal = lineTaxable + lineTax;
        const lineMargin = unitPrice > 0 ? (((unitPrice - costPrice) / unitPrice) * 100).toFixed(1) : 0;
        const stockQty = prod.stockQuantity !== undefined ? prod.stockQuantity : 0;

        return `
        <tr class="border-b border-slate-800/60">
            <td class="p-2 w-8 text-center font-mono text-xs text-slate-500">${idx + 1}</td>
            <td class="p-2">
                <select onchange="updateInvoiceProduct(${idx}, this.value)" class="w-full bg-slate-950 border border-slate-800 rounded-lg p-2 text-xs text-white">
                    ${globalProducts.map(p => `<option value="${p.productID}" ${String(line.productId) === String(p.productID) ? 'selected' : ''}>${p.productName} (متاح: ${p.stockQuantity})</option>`).join('')}
                </select>
                <div class="flex items-center gap-2 mt-1 text-[10px]">
                    <span class="${stockQty < 5 ? 'text-rose-400 font-bold' : 'text-slate-400'}">المخزون المتوفر: ${stockQty} وحدة</span>
                    <span class="text-indigo-400 font-bold">الهامش: ${lineMargin}%</span>
                </div>
            </td>
            <td class="p-2 w-24">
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
    }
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
        const tax = taxable * ((l.taxRate || 14) / 100);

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

    document.getElementById('cinvSubtotal').innerText = `${subtotal.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('cinvTotalDiscount').innerText = `${totalDiscount.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('cinvTotalTax').innerText = `${totalTax.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('cinvGrandTotal').innerText = `${grandTotal.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('cinvRemaining').innerText = `${remaining.toFixed(2)} ${globalSettings.currencySymbol}`;

    checkCustomerCreditLimit(remaining);
}

async function checkCustomerCreditLimit(additionalAmount = 0) {
    const custId = parseInt(document.getElementById('cinvCustomer')?.value, 10);
    if (!custId) {
        document.getElementById('cinvCreditBadge').innerText = 'اختر العميل لمعاينة رصيده الائتماني';
        document.getElementById('cinvCreditWarningBox').classList.add('hidden');
        return;
    }

    try {
        const res = await apiFetch(`${API_URL}/Customers/${custId}/CreditStatus`);
        if (!res.ok) return;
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
        console.error(e);
    }
}

async function handleCommercialInvoiceSubmit(e) {
    e.preventDefault();
    const custId = parseInt(document.getElementById('cinvCustomer').value, 10);
    const whId = parseInt(document.getElementById('cinvWarehouse').value, 10);
    const ccVal = document.getElementById('cinvCostCenter').value;
    const relVal = document.getElementById('cinvRelatedId').value;

    const payload = {
        documentType: document.getElementById('cinvDocType').value,
        referenceNumber: document.getElementById('cinvRefNumber').value.trim() || null,
        relatedInvoiceID: relVal ? parseInt(relVal, 10) : null,
        customerID: custId,
        warehouseID: whId,
        costCenterID: ccVal ? parseInt(ccVal, 10) : null,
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
            discountRate: parseFloat(l.discountRate) || 0,
            taxRate: parseFloat(l.taxRate !== undefined ? l.taxRate : 14)
        }))
    };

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
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "فشل إصدار المستند التجاري", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء إصدار المستند", "error");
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
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "تعذر تحويل المستند", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء التحويل", "error");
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
    const payload = {
        amount: parseFloat(document.getElementById('payAmount').value) || 0,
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
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "تعذر تسجيل السداد", "error");
        }
    } catch (e) {
        showToast("خطأ أثناء تسجيل السداد", "error");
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
        showToast("تعذر تحميل بيانات الفاتورة للطباعة", "error");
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
                <p class="text-[10px]">${inv.issueDate ? new Date(inv.issueDate).toLocaleString('ar-EG') : '-'}</p>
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
        ptext.innerText = `${cs.creditUsagePercent}% من الحد الائتماني مستخدم`;

        if (cs.creditUsagePercent >= 100) {
            pbar.className = 'bg-rose-500 h-2.5 rounded-full';
        } else if (cs.creditUsagePercent >= 80) {
            pbar.className = 'bg-amber-500 h-2.5 rounded-full';
        } else {
            pbar.className = 'bg-emerald-500 h-2.5 rounded-full';
        }

        document.getElementById('customerCreditModal').classList.remove('hidden');
    } catch (e) {
        showToast("تعذر جلب الموقف الائتماني للعميل", "error");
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
            <td class="p-4 text-slate-600">${escapeHtml(w.branch?.nameAr || globalBranches.find(branch => Number(branch.branchID) === Number(w.branchID))?.nameAr || (w.branchID ? `#${w.branchID}` : 'غير معيّن'))}</td>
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
        .map(branch => `<option value="${branch.branchID}">${escapeHtml(branch.code)} - ${escapeHtml(branch.nameAr)}</option>`)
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
            const branchName = warehouse.branch?.nameAr ||
                globalBranches.find(branch => Number(branch.branchID) === Number(warehouse.branchID))?.nameAr ||
                (warehouse.branchID ? `#${warehouse.branchID}` : 'بدون فرع');
            return `<option value="${warehouse.warehouseID}">${escapeHtml(warehouse.warehouseName)} — ${escapeHtml(branchName)}</option>`;
        })
        .join('');
    if (sourceSelect) sourceSelect.innerHTML = warehouseOptions;
    if (destinationSelect) destinationSelect.innerHTML = warehouseOptions;
    updateStockMovementFields();
}

async function loadStockModule() {
    setStatusMessage('stockStatus', 'جارٍ تحميل الأصناف والمستودعات وحركات المخزون...');
    try {
        const [productsResponse, warehousesResponse, movementsResponse] = await Promise.all([
            apiFetch(`${API_URL}/Products`),
            apiFetch(`${API_URL}/Warehouses`, { includeBranchContext: false }),
            apiFetch(`${API_URL}/StockMovements?limit=100`)
        ]);
        if (!productsResponse.ok) throw new Error(await getApiErrorMessage(productsResponse, 'تعذر تحميل الأصناف.'));
        if (!warehousesResponse.ok) throw new Error(await getApiErrorMessage(warehousesResponse, 'تعذر تحميل المستودعات المصرح بها.'));
        if (!movementsResponse.ok) throw new Error(await getApiErrorMessage(movementsResponse, 'تعذر تحميل حركات المخزون.'));

        globalProducts = await productsResponse.json();
        stockWarehouses = await warehousesResponse.json();
        globalStockMovements = await movementsResponse.json();
        populateStockMovementSelects();
        renderStockMovements();
        setStatusMessage('stockStatus', `تم تحميل ${globalStockMovements.length} حركة حديثة. الفرع المحدد يطبّق على سجل الحركات.`);
    } catch (error) {
        console.error(error);
        setStatusMessage('stockStatus', error.message || 'تعذر تحميل بيانات المخزون.', true);
    }
}

function renderStockMovements() {
    const tbody = document.getElementById('stockMovementsTableBody');
    if (!tbody) return;
    if (!globalStockMovements.length) {
        tbody.innerHTML = '<tr><td colspan="8" class="p-6 text-center text-slate-500">لا توجد حركات مخزون للفلاتر المحددة.</td></tr>';
        return;
    }
    const movementLabels = { StockIn: 'إدخال', StockOut: 'صرف', Transfer: 'تحويل' };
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
            <td class="p-3 text-xs">${movement.createdAt ? new Date(movement.createdAt).toLocaleString('ar-KW') : '—'}</td>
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
        showToast('يجب أن تكون الكمية عدداً صحيحاً أكبر من صفر.', 'error');
        return;
    }
    if (movementType === 'Transfer' && payload.sourceWarehouseID === payload.destinationWarehouseID) {
        showToast('يجب أن يكون مستودع المصدر مختلفاً عن مستودع الوجهة.', 'error');
        return;
    }

    const submitButton = form.querySelector('button[type="submit"]');
    const originalButtonText = submitButton?.textContent;
    if (submitButton) {
        submitButton.disabled = true;
        submitButton.textContent = 'جارٍ تسجيل الحركة...';
    }
    setStatusMessage('stockStatus', 'جارٍ التحقق من الرصيد وتسجيل الحركة...');
    try {
        const response = await apiFetch(`${API_URL}/StockMovements`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        });
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر تسجيل حركة المخزون.'));
        showToast('تم تسجيل حركة المخزون بنجاح.', 'success');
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
    setStatusMessage('pricingStatus', 'جارٍ تحميل مصفوفة الأسعار...');
    try {
        const [pricesResponse, productsResponse, customersResponse] = await Promise.all([
            apiFetch(`${API_URL}/ProductPrices`),
            apiFetch(`${API_URL}/Products`),
            apiFetch(`${API_URL}/Customers`)
        ]);
        if (!pricesResponse.ok) throw new Error(await getApiErrorMessage(pricesResponse, 'تعذر تحميل مصفوفة الأسعار.'));
        if (!productsResponse.ok) throw new Error(await getApiErrorMessage(productsResponse, 'تعذر تحميل الأصناف.'));
        if (!customersResponse.ok) throw new Error(await getApiErrorMessage(customersResponse, 'تعذر تحميل العملاء.'));
        globalProductPrices = await pricesResponse.json();
        globalProducts = await productsResponse.json();
        globalCustomers = await customersResponse.json();
        populatePricingSelects();
        renderPricingMatrix();
        setStatusMessage('pricingStatus', `تم تحميل ${globalProductPrices.length} سعراً ضمن الفروع المصرح بها.`);
    } catch (error) {
        console.error(error);
        setStatusMessage('pricingStatus', error.message || 'تعذر تحميل مصفوفة الأسعار.', true);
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
            .map(branch => `<option value="${branch.branchID}">${escapeHtml(branch.code)} - ${escapeHtml(branch.nameAr)}</option>`)
            .join('');
        branchSelect.value = currentBranchId ? String(currentBranchId) : '';
    }
    if (filterSelect) {
        const previousValue = filterSelect.value;
        const activeBranches = globalBranches.filter(branch => branch.isActive !== false);
        filterSelect.innerHTML = '<option value="">كل النطاقات المصرح بها</option>' + activeBranches
            .map(branch => `<option value="${branch.branchID}">${escapeHtml(branch.code)} - ${escapeHtml(branch.nameAr)}</option>`)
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
            <td class="p-3">${escapeHtml(branch?.nameAr || (price.branchID ? `الفرع #${price.branchID}` : 'كل الفروع'))}</td>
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
        setStatusMessage('forecastStatus', 'الفترة التاريخية من 1 إلى 36 شهراً والتوقع من 1 إلى 12 شهراً.', true);
        return;
    }
    const button = document.getElementById('btnLoadForecast');
    if (button) button.disabled = true;
    setStatusMessage('forecastStatus', 'جارٍ تحميل البيانات التاريخية وحساب التوقعات...');
    try {
        const params = new URLSearchParams({ historyMonths: String(historyMonths), forecastMonths: String(forecastMonths) });
        const response = await apiFetch(`${API_URL}/Finance/Forecast?${params}`);
        if (!response.ok) throw new Error(await getApiErrorMessage(response, 'تعذر تحميل التوقعات المالية.'));
        const forecast = await response.json();
        renderFinanceForecast(forecast);
        const methodNames = { LinearTrend: 'اتجاه خطي تاريخي', HistoricalAverage: 'متوسط تاريخي', NoHistory: 'لا توجد بيانات تاريخية كافية' };
        const branch = currentBranchId ? globalBranches.find(item => Number(item.branchID) === Number(currentBranchId))?.nameAr : 'كل الفروع المصرح بها';
        setStatusMessage('forecastStatus', `${methodNames[forecast.method] || forecast.method} — أشهر مرصودة: ${forecast.observedMonths} — الفرع: ${branch || `#${currentBranchId}`}`);
    } catch (error) {
        console.error(error);
        setStatusMessage('forecastStatus', error.message || 'تعذر تحميل التوقعات المالية.', true);
    } finally {
        if (button) button.disabled = false;
    }
}

function renderFinanceForecast(data) {
    const tbody = document.getElementById('forecastTableBody');
    if (tbody) {
        const rows = [
            ...(data.historical || []).map(item => ({ ...item, category: 'فعلي' })),
            ...(data.forecast || []).map(item => ({ ...item, category: 'متوقع' }))
        ];
        tbody.innerHTML = rows.length ? rows.map(item => `
            <tr class="border-b border-slate-200 ${item.category === 'متوقع' ? 'bg-indigo-50/60' : ''}">
                <td class="p-3 font-mono">${escapeHtml(item.month)}</td>
                <td class="p-3">${item.category}</td>
                <td class="p-3 font-mono text-emerald-700" dir="ltr">${formatCurrency(item.revenue)}</td>
                <td class="p-3 font-mono text-rose-700" dir="ltr">${formatCurrency(item.expenses)}</td>
                <td class="p-3 font-mono font-bold ${item.netProfit >= 0 ? 'text-blue-700' : 'text-rose-700'}" dir="ltr">${formatCurrency(item.netProfit)}</td>
            </tr>`).join('') : '<tr><td colspan="5" class="p-6 text-center text-slate-500">لا توجد بيانات للفترة المحددة.</td></tr>';
    }
    const methodNames = { LinearTrend: 'اتجاه خطي تاريخي', HistoricalAverage: 'متوسط تاريخي', NoHistory: 'لا توجد بيانات تاريخية كافية' };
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
        { label: 'الإيرادات الفعلية', data: [...values('revenue', historical), ...emptyValues(projection.length)], borderColor: '#059669', backgroundColor: '#059669', tension: 0.25 },
        { label: 'الإيرادات المتوقعة', data: [...emptyValues(historical.length), ...values('revenue', projection)], borderColor: '#059669', backgroundColor: '#059669', borderDash: [6, 4], tension: 0.25 },
        { label: 'المصروفات الفعلية', data: [...values('expenses', historical), ...emptyValues(projection.length)], borderColor: '#e11d48', backgroundColor: '#e11d48', tension: 0.25 },
        { label: 'المصروفات المتوقعة', data: [...emptyValues(historical.length), ...values('expenses', projection)], borderColor: '#e11d48', backgroundColor: '#e11d48', borderDash: [6, 4], tension: 0.25 },
        { label: 'صافي الربح المتوقع', data: [...emptyValues(historical.length), ...values('netProfit', projection)], borderColor: '#4f46e5', backgroundColor: '#4f46e5', borderDash: [6, 4], tension: 0.25 }
    ];
    forecastChartInst = new Chart(chart.getContext('2d'), {
        type: 'line',
        data: { labels, datasets },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            interaction: { intersect: false, mode: 'index' },
            plugins: { legend: { position: 'bottom', labels: { font: { family: 'Cairo' } } } },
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
        const res = await apiFetch(`${API_URL}/Users`);
        if (!res.ok) throw new Error();
        globalUsers = await res.json();
        renderUsersTable();
    } catch (e) {
        console.error(e);
        showToast('تعذر تحميل المستخدمين', 'error');
    }
}

function renderUsersTable() {
    const tbody = document.getElementById('usersTableBody');
    if (!tbody) return;
    if (!globalUsers.length) {
        tbody.innerHTML = '<tr><td colspan="8" class="p-6 text-center text-slate-500 font-semibold">لا يوجد مستخدمون</td></tr>';
        return;
    }
    tbody.innerHTML = globalUsers.map(user => `
        <tr class="hover:bg-slate-50 border-b border-slate-100">
            <td class="p-4 font-mono text-slate-500">#${user.id}</td>
            <td class="p-4 font-mono font-bold text-blue-700">${user.username}</td>
            <td class="p-4 text-slate-600 font-mono text-xs">${user.email || '-'}</td>
            <td class="p-4 font-bold text-slate-900">${user.fullName}</td>
            <td class="p-4"><span class="px-2 py-0.5 rounded text-[10px] font-bold bg-blue-50 text-blue-700 border border-blue-200">${user.role}</span></td>
            <td class="p-4"><span class="px-2 py-0.5 rounded text-[10px] font-bold ${user.isActive ? 'bg-emerald-50 text-emerald-700 border border-emerald-200' : 'bg-rose-50 text-rose-700 border border-rose-200'}">${user.isActive ? 'نشط' : 'معطل'}</span></td>
            <td class="p-4 text-slate-500 text-xs">${user.createdAt ? String(user.createdAt).slice(0, 10) : '-'}</td>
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
    const passwordInput = document.getElementById('uPassword');
    passwordInput.value = '';
    passwordInput.required = !user;
    document.getElementById('uPasswordHint').textContent = user ? '(اتركها فارغة للإبقاء على كلمة المرور الحالية)' : '(6 أحرف فأكثر)';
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
        isActive: document.getElementById('uIsActive').checked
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
    try {
        const res = await apiFetch(`${API_URL}/Suppliers`);
        if (!res.ok) throw new Error();
        globalSuppliers = await res.json();
    } catch (e) {}
}

async function loadPurchasesTable() {
    try {
        const res = await apiFetch(`${API_URL}/PurchaseOrders`);
        if (!res.ok) throw new Error();
        globalPurchaseOrders = await res.json();
    } catch (e) {}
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
            type: 'bar',
            data: {
                labels: data.monthlyTrends.map(t => t.month),
                datasets: [
                    { label: 'الإيرادات', data: data.monthlyTrends.map(t => t.revenue), backgroundColor: '#10b981', borderRadius: 4 },
                    { label: 'المشتريات والتكاليف', data: data.monthlyTrends.map(t => t.purchases), backgroundColor: '#f59e0b', borderRadius: 4 },
                    { label: 'المصروفات', data: data.monthlyTrends.map(t => t.expenses), backgroundColor: '#ef4444', borderRadius: 4 }
                ]
            },
            options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { labels: { color: '#94a3b8', font: { family: 'Cairo' } } } } }
        });
    }
}

async function loadAuditLogsTable() {
    try {
        const res = await apiFetch(`${API_URL}/AuditLogs?limit=100`);
        if (!res.ok) throw new Error();
        globalAuditLogs = await res.json();
        const tbody = document.getElementById('auditTableBody');
        if (!tbody) return;
        tbody.innerHTML = globalAuditLogs.map(l => `
            <tr class="hover:bg-slate-900/60 border-b border-slate-800/40 text-xs">
                <td class="p-3 font-mono text-slate-500">#${l.logID}</td>
                <td class="p-3"><span class="px-2 py-0.5 rounded text-[10px] font-bold bg-indigo-500/20 text-indigo-300 font-mono">${l.action}</span></td>
                <td class="p-3 font-bold text-white font-mono">${l.entityName} (#${l.entityID})</td>
                <td class="p-3 text-slate-400 font-mono">${new Date(l.timestamp).toLocaleString('ar-EG')}</td>
                <td class="p-3 text-purple-400 font-bold">${l.performedBy}</td>
                <td class="p-3 text-slate-300">${l.details || '-'}</td>
            </tr>`).join('');
    } catch (e) {}
}

async function loadSettings() {
    try {
        const res = await apiFetch(`${API_URL}/Settings`);
        if (res.ok) {
            const data = await res.json();
            if (data && data.companyName) globalSettings = data;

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

            const companyName = document.getElementById('topbarCompanyName');
            if (companyName && globalSettings.companyName) companyName.textContent = globalSettings.companyName;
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
        loadInvoicesTable()
    ];
    if (['Admin', 'Accountant', 'Sales', 'Warehouse'].includes(currentUserRole)) requests.push(loadWarehousesTable());
    if (currentUserRole === 'Admin' || currentUserRole === 'Accountant') requests.push(loadCostCenters());
    if (currentUserRole === 'Admin' || currentUserRole === 'Accountant') requests.push(loadFinanceData());
    await Promise.all(requests);
}

function exportCurrentStatementToCSV() {
    if (statementSubTab === 'tb') {
        exportTrialBalanceToCSV();
        return;
    }

    if (statementSubTab === 'is' && lastIncomeStatement) {
        const data = lastIncomeStatement;
        const rows = [];
        (data.revenues || []).forEach(r => rows.push(['إيراد', r.accountCode, r.accountName, r.amount]));
        (data.costOfGoodsSold || []).forEach(r => rows.push(['تكلفة البضاعة المباعة', r.accountCode, r.accountName, r.amount]));
        (data.operatingExpenses || []).forEach(r => rows.push(['مصروف تشغيلي', r.accountCode, r.accountName, r.amount]));
        rows.push(['الإجمالي', '', 'صافي الدخل', data.netIncome]);
        exportToCsv('قائمة_الدخل', ['القسم', 'كود الحساب', 'اسم الحساب', 'المبلغ'], rows);
        return;
    }

    if (statementSubTab === 'bs' && lastBalanceSheet) {
        const data = lastBalanceSheet;
        const rows = [];
        (data.assets || []).forEach(r => rows.push(['الأصول', r.accountCode, r.accountName, r.amount]));
        (data.liabilities || []).forEach(r => rows.push(['الالتزامات', r.accountCode, r.accountName, r.amount]));
        (data.equity || []).forEach(r => rows.push(['حقوق الملكية', r.accountCode, r.accountName, r.amount]));
        rows.push(['الإجمالي', '', 'إجمالي الأصول', data.totalAssets]);
        rows.push(['الإجمالي', '', 'إجمالي الالتزامات وحقوق الملكية', data.totalLiabilitiesAndEquity]);
        exportToCsv('الميزانية_العمومية', ['القسم', 'كود الحساب', 'اسم الحساب', 'المبلغ'], rows);
    }
}

function printFinancialStatement() {
    window.print();
}

function exportJournalEntriesToCSV() {
    const headers = ['رقم القيد', 'التاريخ', 'البيان', 'النوع', 'المبلغ', 'الحالة', 'المرجع'];
    const rows = globalJournalEntries.map(entry => [
        entry.entryNumber || entry.entryID,
        entry.transactionDate ? String(entry.transactionDate).slice(0, 10) : '',
        entry.description,
        entry.type,
        entry.amount,
        entry.status,
        entry.referenceNumber || ''
    ]);
    exportToCsv('دفتر_اليومية', headers, rows);
}

function exportAuditLogsToCSV() {
    const headers = ['#', 'الإجراء', 'الكيان', 'المعرّف', 'التاريخ', 'المنفذ', 'التفاصيل'];
    const rows = globalAuditLogs.map(log => [
        log.logID, log.action, log.entityName, log.entityID,
        log.timestamp ? new Date(log.timestamp).toLocaleString('ar-EG') : '',
        log.performedBy, log.details || ''
    ]);
    exportToCsv('سجل_التدقيق', headers, rows);
}

function printCurrentInvoice() {
    window.print();
}

function closePrintModal() {
    document.getElementById('invoicePrintModal')?.classList.add('hidden');
}

window.addEventListener('DOMContentLoaded', async () => {
    await restoreSession();
});
