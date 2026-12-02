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

// Active User & RBAC Context
let currentUserRole = localStorage.getItem('ERP_USER_ROLE') || 'Admin';

function setAppRole(role) {
    currentUserRole = role;
    localStorage.setItem('ERP_USER_ROLE', role);
    const badge = document.getElementById('activeRoleBadge');
    if (badge) {
        const titles = {
            'Admin': 'مدير النظام (كامل الصلاحيات)',
            'Accountant': 'محاسب مالي (المالية والفواتير والتقارير)',
            'Sales': 'مسؤول مبيعات (العملاء والعروض والفواتير)',
            'Warehouse': 'أمين مستودع (المخازن والأصناف والتوريدات)'
        };
        badge.innerText = titles[role] || role;
    }
    showToast(`تم التبديل إلى دور: ${role}`, 'success');
}

// Global API Fetch wrapper with automatic X-User-Role injection
async function apiFetch(url, options = {}) {
    options.headers = options.headers || {};
    if (!(options.headers instanceof Headers)) {
        options.headers['X-User-Role'] = currentUserRole;
    } else {
        options.headers.set('X-User-Role', currentUserRole);
    }
    return fetch(url, options);
}

// ============================================================================
// RESET API FUNCTIONALITY
// ============================================================================
function resetApiConfig() {
    localStorage.removeItem('ENTERPRISE_API_URL');
    showToast("تم إعادة ضبط إعدادات API وتسجيل الخروج", "error");
    
    // Clear user role session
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
let globalInvoices = [];
let globalSalesOrders = [];
let globalSuppliers = [];
let globalPurchaseOrders = [];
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

// Toast Notifications
function showToast(message, type = 'success') {
    const container = document.getElementById('toastContainer');
    if (!container) return;
    const toast = document.createElement('div');
    const bg = type === 'success' ? 'bg-emerald-950/90 border-emerald-500/40 text-emerald-300' : 'bg-rose-950/90 border-rose-500/40 text-rose-300';
    const icon = type === 'success' ? 'fa-circle-check text-emerald-400' : 'fa-circle-exclamation text-rose-400';
    toast.className = `${bg} backdrop-blur-xl border px-4 py-3 rounded-xl shadow-2xl flex items-center gap-3 text-xs font-bold transition-all duration-300 pointer-events-auto transform translate-y-2 opacity-0`;
    toast.innerHTML = `<i class="fa-solid ${icon} text-base"></i><span>${message}</span>`;
    container.appendChild(toast);
    setTimeout(() => toast.classList.remove('translate-y-2', 'opacity-0'), 10);
    setTimeout(() => {
        toast.classList.add('opacity-0', '-translate-y-2');
        setTimeout(() => toast.remove(), 300);
    }, 4000);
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
function switchSection(sectionId) {
    const sections = ['dashboard', 'products', 'customers', 'warehouses', 'sales', 'coa', 'statements', 'suppliers', 'purchases', 'finance', 'hr', 'audit', 'settings'];
    sections.forEach(sec => {
        const el = document.getElementById(`section-${sec}`);
        if (el) el.classList.add('hidden');
        const btn = document.getElementById(`nav-${sec}`);
        if (btn) btn.className = "w-full flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-slate-400 hover:text-white hover:bg-slate-800/60 transition-all";
    });

    const activeSection = document.getElementById(`section-${sectionId}`);
    if (activeSection) activeSection.classList.remove('hidden');

    const activeBtn = document.getElementById(`nav-${sectionId}`);
    if (activeBtn) {
        activeBtn.className = "w-full flex items-center gap-3 px-3.5 py-2.5 rounded-xl font-bold transition-all bg-gradient-to-r from-indigo-600 to-blue-600 text-white shadow-lg shadow-indigo-600/25";
    }

    if (sectionId === 'dashboard') loadDashboardData();
    if (sectionId === 'products') loadProductsTable();
    if (sectionId === 'customers') loadCustomersTable();
    if (sectionId === 'warehouses') loadWarehousesTable();
    if (sectionId === 'sales') { loadInvoicesTable(); loadSalesTable(); }
    if (sectionId === 'coa') loadChartOfAccounts();
    if (sectionId === 'statements') loadFinancialStatements();
    if (sectionId === 'suppliers') loadSuppliersTable();
    if (sectionId === 'purchases') loadPurchasesTable();
    if (sectionId === 'finance') loadFinanceData();
    if (sectionId === 'hr') { loadEmployeesTable(); loadPayrollTable(); }
    if (sectionId === 'audit') loadAuditLogsTable();
    if (sectionId === 'settings') loadSettings();
}

// =========================================================================
// 1. CHART OF ACCOUNTS (COA) ENGINE
// =========================================================================
let coaViewMode = 'tree'; // 'tree' or 'table'

async function loadChartOfAccounts() {
    try {
        const res = await apiFetch(`${API_URL}/Accounts`);
        if (!res.ok) throw new Error();
        globalAccounts = await res.json();
        renderChartOfAccounts();
    } catch (e) {
        console.error(e);
        showToast("تعذر تحميل دليل الحسابات", "error");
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
let statementSubTab = 'tb'; // 'tb' or 'is'

function setStatementSubTab(tab) {
    statementSubTab = tab;
    document.getElementById('tbViewContainer').classList.toggle('hidden', tab !== 'tb');
    document.getElementById('isViewContainer').classList.toggle('hidden', tab !== 'is');
    document.getElementById('btnSubTabTb').className = tab === 'tb' ? 'px-4 py-2 rounded-xl text-xs font-bold bg-indigo-600 text-white' : 'px-4 py-2 rounded-xl text-xs font-bold bg-slate-800 text-slate-400 hover:text-white';
    document.getElementById('btnSubTabIs').className = tab === 'is' ? 'px-4 py-2 rounded-xl text-xs font-bold bg-indigo-600 text-white' : 'px-4 py-2 rounded-xl text-xs font-bold bg-slate-800 text-slate-400 hover:text-white';
    loadFinancialStatements();
}

async function loadFinancialStatements() {
    const start = document.getElementById('statementsStartDate')?.value;
    const end = document.getElementById('statementsEndDate')?.value;
    let params = '';
    if (start) params += `startDate=${encodeURIComponent(start)}&`;
    if (end) params += `endDate=${encodeURIComponent(end)}&`;

    if (statementSubTab === 'tb') {
        try {
            const res = await apiFetch(`${API_URL}/Finance/TrialBalance?${params}`);
            if (!res.ok) throw new Error();
            const tb = await res.json();
            renderTrialBalance(tb);
        } catch (e) {
            console.error(e);
            showToast("تعذر تحميل ميزان المراجعة", "error");
        }
    } else {
        try {
            const res = await apiFetch(`${API_URL}/Finance/IncomeStatement?${params}`);
            if (!res.ok) throw new Error();
            const isRep = await res.json();
            renderIncomeStatement(isRep);
        } catch (e) {
            console.error(e);
            showToast("تعذر تحميل قائمة الدخل", "error");
        }
    }
}

function renderTrialBalance(data) {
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
                <td class="p-3 text-xs font-mono">${a.openingDebit > 0 ? a.openingDebit.toFixed(2) : '-'} / ${a.openingCredit > 0 ? a.openingCredit.toFixed(2) : '-'}</td>
                <td class="p-3 text-xs font-mono text-emerald-400">${a.periodDebit > 0 ? a.periodDebit.toFixed(2) : '-'}</td>
                <td class="p-3 text-xs font-mono text-amber-400">${a.periodCredit > 0 ? a.periodCredit.toFixed(2) : '-'}</td>
                <td class="p-3 text-xs font-mono font-bold ${a.endingDebit > 0 ? 'text-emerald-400' : 'text-amber-400'}">${a.endingDebit > 0 ? a.endingDebit.toFixed(2) + ' (مدين)' : a.endingCredit.toFixed(2) + ' (دائن)'}</td>
            </tr>`).join('');
    }

    document.getElementById('tbTotalDebit').innerText = `${data.totalDebit.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('tbTotalCredit').innerText = `${data.totalCredit.toFixed(2)} ${globalSettings.currencySymbol}`;
    const badge = document.getElementById('tbBalancedBadge');
    if (data.isBalanced) {
        badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-emerald-500/20 text-emerald-400 border border-emerald-500/30 flex items-center gap-1.5';
        badge.innerHTML = '<i class="fa-solid fa-circle-check"></i> الميزان متزن تماماً (Debit = Credit)';
    } else {
        badge.className = 'px-3 py-1 rounded-xl text-xs font-bold bg-rose-500/20 text-rose-400 border border-rose-500/30 flex items-center gap-1.5';
        badge.innerHTML = `<i class="fa-solid fa-triangle-exclamation"></i> غير متزن (الفرق: ${Math.abs(data.totalDebit - data.totalCredit).toFixed(2)})`;
    }
}

function renderIncomeStatement(data) {
    document.getElementById('isTotalRevenue').innerText = `${data.totalRevenue.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('isTotalCogs').innerText = `${data.totalCogs.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('isGrossProfit').innerText = `${data.grossProfit.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('isGrossMargin').innerText = `هامش مجمل الربح: ${data.grossMarginPercent}%`;
    document.getElementById('isTotalExpenses').innerText = `${data.totalOperatingExpenses.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('isNetIncome').innerText = `${data.netIncome.toFixed(2)} ${globalSettings.currencySymbol}`;
    document.getElementById('isNetMargin').innerText = `هامش صافي الربح: ${data.netProfitMarginPercent}%`;

    const netBox = document.getElementById('isNetBox');
    if (netBox) {
        netBox.className = data.netIncome >= 0 ? "glass-card p-5 rounded-2xl border-emerald-500/30 bg-emerald-950/20" : "glass-card p-5 rounded-2xl border-rose-500/30 bg-rose-950/20";
    }

    const revList = document.getElementById('isRevenueList');
    revList.innerHTML = (data.revenues && data.revenues.length) ? data.revenues.map(r => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${r.accountCode} - ${r.accountName}</span>
            <span class="font-mono text-emerald-400 font-bold">${r.amount.toFixed(2)} ${globalSettings.currencySymbol}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">لا توجد بنود إيرادات</p>';

    const cogsList = document.getElementById('isCogsList');
    cogsList.innerHTML = (data.costOfGoodsSold && data.costOfGoodsSold.length) ? data.costOfGoodsSold.map(c => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${c.accountCode} - ${c.accountName}</span>
            <span class="font-mono text-amber-400 font-bold">${c.amount.toFixed(2)} ${globalSettings.currencySymbol}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">لا توجد تكلفة بضاعة مباعة</p>';

    const expList = document.getElementById('isExpenseList');
    expList.innerHTML = (data.operatingExpenses && data.operatingExpenses.length) ? data.operatingExpenses.map(e => `
        <div class="flex justify-between py-2 border-b border-slate-800/60 text-xs">
            <span class="text-slate-300 font-bold">${e.accountCode} - ${e.accountName}</span>
            <span class="font-mono text-rose-400 font-bold">${e.amount.toFixed(2)} ${globalSettings.currencySymbol}</span>
        </div>`).join('') : '<p class="text-slate-500 text-xs py-2">لا توجد مصروفات تشغيلية</p>';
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
        if (!res.ok) throw new Error();
        globalProducts = await res.json();
        renderProducts(globalProducts);
    } catch (e) {
        console.error(e);
    }
}

function renderProducts(list) {
    const tbody = document.getElementById('productsTableBody');
    if (!tbody) return;
    const paged = paginate(list, 'products');

    if (!paged || paged.length === 0) {
        tbody.innerHTML = `<tr><td colspan="7" class="p-8 text-center text-slate-500 font-semibold">لا توجد منتجات مسجلة</td></tr>`;
    } else {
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
                <td class="p-4 font-mono text-indigo-400 font-bold">${p.sku}</td>
                <td class="p-4 text-white font-bold">${p.productName}</td>
                <td class="p-4 text-emerald-400 font-mono font-bold">${parseFloat(p.unitPrice).toFixed(2)} ${globalSettings.currencySymbol}</td>
                <td class="p-4 text-slate-400 font-mono">${parseFloat(p.costPrice).toFixed(2)} ${globalSettings.currencySymbol}</td>
                <td class="p-4">${stockBadge}</td>
                <td class="p-4 text-center space-x-1.5 space-x-reverse">
                    <button type="button" onclick="editProduct(${pid})" class="bg-amber-500/10 text-amber-400 hover:bg-amber-500/20 border border-amber-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">تعديل</button>
                    <button type="button" onclick="deleteProduct(${pid})" class="bg-rose-500/10 text-rose-400 hover:bg-rose-500/20 border border-rose-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">حذف</button>
                </td>
            </tr>`;
        }).join('');
    }
    renderPaginationControls('productsPagination', list, 'products', 'changeProductsPage');
}

function changeProductsPage(p) { pageState.products.current = p; renderProducts(globalProducts); }

function openProductModal() {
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
        if (!res.ok) throw new Error();
        globalCustomers = await res.json();
        renderCustomers(globalCustomers);
    } catch (e) {
        console.error(e);
    }
}

function renderCustomers(list) {
    const tbody = document.getElementById('customersTableBody');
    if (!tbody) return;
    const paged = paginate(list, 'customers');

    if (!paged || paged.length === 0) {
        tbody.innerHTML = `<tr><td colspan="8" class="p-8 text-center text-slate-500 font-semibold">لا يوجد عملاء مسجلين</td></tr>`;
    } else {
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
                    <button type="button" onclick="editCustomer(${c.customerID})" class="bg-purple-500/10 text-purple-400 hover:bg-purple-500/20 border border-purple-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">تعديل</button>
                    <button type="button" onclick="deleteCustomer(${c.customerID})" class="bg-rose-500/10 text-rose-400 hover:bg-rose-500/20 border border-rose-500/20 px-2.5 py-1 rounded-lg text-xs font-bold">حذف</button>
                </td>
            </tr>`).join('');
    }
    renderPaginationControls('customersPagination', list, 'customers', 'changeCustomersPage');
}

function changeCustomersPage(p) { pageState.customers.current = p; renderCustomers(globalCustomers); }

function openCustomerModal() {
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
async function loadWarehousesTable() {
    try {
        const res = await apiFetch(`${API_URL}/Warehouses`);
        if (!res.ok) throw new Error();
        globalWarehouses = await res.json();
    } catch (e) {}
}

async function loadCostCenters() {
    try {
        const res = await apiFetch(`${API_URL}/CostCenters`);
        if (!res.ok) throw new Error();
        globalCostCenters = await res.json();
    } catch (e) {}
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
    try {
        const res = await apiFetch(`${API_URL}/Finance/Entries`);
        if (res.ok) {
            globalJournalEntries = await res.json();
            renderJournalEntries(globalJournalEntries);
        }
        const sumRes = await apiFetch(`${API_URL}/Finance/Summary`);
        if (sumRes.ok) {
            const sum = await sumRes.json();
            document.getElementById('financeTotalRevenue').innerText = `${sum.totalSalesRevenue.toFixed(2)} ${globalSettings.currencySymbol}`;
            document.getElementById('financeTotalPurchases').innerText = `${sum.totalPurchaseCosts.toFixed(2)} ${globalSettings.currencySymbol}`;
            document.getElementById('financeTotalExpenses').innerText = `${sum.generalExpenses.toFixed(2)} ${globalSettings.currencySymbol}`;
            document.getElementById('financeNetProfit').innerText = `${sum.netProfit.toFixed(2)} ${globalSettings.currencySymbol}`;
            document.getElementById('financeMarginPercent').innerText = `${sum.profitMarginPercent}%`;
            renderFinanceCharts(sum);
        }
    } catch (e) {}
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
                <td class="p-3 font-mono font-black text-emerald-400">${parseFloat(j.amount).toFixed(2)} ${globalSettings.currencySymbol}</td>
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
        }
    } catch (e) {}
}

async function loadDashboardData() {
    await Promise.all([
        loadSettings(),
        loadProductsTable(),
        loadCustomersTable(),
        loadWarehousesTable(),
        loadCostCenters(),
        loadInvoicesTable(),
        loadFinanceData()
    ]);
}

window.addEventListener('DOMContentLoaded', async () => {
    setAppRole(currentUserRole);
    await loadDashboardData();
});
