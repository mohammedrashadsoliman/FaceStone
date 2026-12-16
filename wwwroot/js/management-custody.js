/**
 * Rana Exclusive Cash Custody (العهدة) Module
 * Extends ManagementDashboardManager without modifying any other department or management cards.
 */
(function () {
  const app = window.ManagementApp;
  if (!app) {
    console.error('[Custody] window.ManagementApp not loaded.');
    return;
  }

  const proto = Object.getPrototypeOf(app);

  function escapeHtmlCustody(str) {
    if (str === null || str === undefined) return '';
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function formatMoneyEgp(amount) {
    const num = Number(amount || 0);
    return num.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' EGP';
  }

  function formatDisplayDateTime(isoStr) {
    if (!isoStr) return '—';
    const d = new Date(isoStr);
    if (Number.isNaN(d.getTime())) return escapeHtmlCustody(isoStr);
    const dd = String(d.getDate()).padStart(2, '0');
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    const yyyy = d.getFullYear();
    const hh = String(d.getHours()).padStart(2, '0');
    const mi = String(d.getMinutes()).padStart(2, '0');
    return `${dd}/${mm}/${yyyy} - ${hh}:${mi}`;
  }

  function formatDisplayDateOnly(isoOrKey) {
    if (!isoOrKey) return '—';
    const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(String(isoOrKey));
    if (match) {
      return `${match[3]}/${match[2]}/${match[1]}`;
    }
    const d = new Date(isoOrKey);
    if (Number.isNaN(d.getTime())) return '—';
    return `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}/${d.getFullYear()}`;
  }

  function generateClientRequestId() {
    if (window.crypto && typeof window.crypto.randomUUID === 'function') {
      return window.crypto.randomUUID();
    }
    return 'tx-' + Date.now() + '-' + Math.random().toString(36).slice(2, 11);
  }

  function paymentBadgeHtml(method, methodAr) {
    let cls = 'custody-pm-cash';
    if (method === 'InstaPay') cls = 'custody-pm-instapay';
    else if (method === 'Vodafone Cash') cls = 'custody-pm-vodafone';
    const label = methodAr ? `${escapeHtmlCustody(methodAr)} (${escapeHtmlCustody(method)})` : escapeHtmlCustody(method);
    return `<span class="custody-pm-badge ${cls}">${label}</span>`;
  }

  proto.initCustodyModule = function () {
    this._custodyState = {
      authorized: false,
      currentRoute: '/management/custody',
      currentSection: null, // 'FACTORY' | 'COMPANY_PERSONAL'
      currentAccountId: null,
      sheetData: null,
      txMap: new Map(),
      isCreatingEmployee: false,
      isSubmittingTx: false,
      pendingClientRequestId: null,
      confirmCallback: null
    };

    this._bindCustodyEvents();
  };

  proto._bindCustodyEvents = function () {
    const backBtn = document.getElementById('custody-btn-back');
    const hubBtn = document.getElementById('custody-btn-back-hub');
    if (backBtn) {
      backBtn.addEventListener('click', () => {
        const route = this._custodyState.currentRoute || '/management/custody';
        if (route.startsWith('/management/custody/sheet/')) {
          if (this._custodyState.currentSection === 'COMPANY_PERSONAL') {
            this.navigateTo('/management/custody/company');
          } else {
            this.navigateTo('/management/custody/factory');
          }
        } else if (route === '/management/custody/factory' || route === '/management/custody/company') {
          this.navigateTo('/management/custody');
        } else {
          this.navigateTo('/management');
        }
      });
    }
    if (hubBtn) {
      hubBtn.addEventListener('click', () => this.navigateTo('/management'));
    }

    const factoryCard = document.getElementById('custody-card-factory');
    const companyCard = document.getElementById('custody-card-company');
    if (factoryCard) factoryCard.addEventListener('click', () => this.navigateTo('/management/custody/factory'));
    if (companyCard) companyCard.addEventListener('click', () => this.navigateTo('/management/custody/company'));

    // Add Employee Modal
    const openAddEmpBtn = document.getElementById('custody-btn-open-add-emp');
    const closeAddEmpBtn = document.getElementById('custody-close-add-emp');
    const cancelAddEmpBtn = document.getElementById('custody-cancel-add-emp');
    const addEmpForm = document.getElementById('custody-form-add-emp');

    if (openAddEmpBtn) {
      openAddEmpBtn.addEventListener('click', () => this._openAddEmployeeModal());
    }
    if (closeAddEmpBtn) {
      closeAddEmpBtn.addEventListener('click', () => this._closeCustodyModal('custody-modal-add-emp'));
    }
    if (cancelAddEmpBtn) {
      cancelAddEmpBtn.addEventListener('click', () => this._closeCustodyModal('custody-modal-add-emp'));
    }
    if (addEmpForm) {
      addEmpForm.addEventListener('submit', (e) => {
        e.preventDefault();
        this._submitAddEmployee();
      });
    }

    // Add / Edit Transaction Modal
    const openAddTxBtn = document.getElementById('custody-btn-open-add-tx');
    const closeTxBtn = document.getElementById('custody-close-tx-modal');
    const cancelTxBtn = document.getElementById('custody-cancel-tx-modal');
    const txForm = document.getElementById('custody-form-tx');

    if (openAddTxBtn) {
      openAddTxBtn.addEventListener('click', () => this._openTransactionModal(null));
    }
    if (closeTxBtn) {
      closeTxBtn.addEventListener('click', () => this._closeCustodyModal('custody-modal-tx'));
    }
    if (cancelTxBtn) {
      cancelTxBtn.addEventListener('click', () => this._closeCustodyModal('custody-modal-tx'));
    }
    if (txForm) {
      txForm.addEventListener('submit', (e) => {
        e.preventDefault();
        this._handleTransactionFormSubmit();
      });
    }

    // Filters
    const historySelect = document.getElementById('custody-filter-history-date');
    const applyFiltersBtn = document.getElementById('custody-btn-apply-filters');
    const resetFiltersBtn = document.getElementById('custody-btn-reset-filters');
    const searchInput = document.getElementById('custody-filter-search');
    const paymentSelect = document.getElementById('custody-filter-payment');

    if (historySelect) {
      historySelect.addEventListener('change', () => {
        if (historySelect.value) {
          const fromEl = document.getElementById('custody-filter-from-date');
          const toEl = document.getElementById('custody-filter-to-date');
          if (fromEl) fromEl.value = '';
          if (toEl) toEl.value = '';
        }
        if (this._custodyState.currentAccountId) {
          this._loadAndRenderSheet(this._custodyState.currentAccountId);
        }
      });
    }
    if (applyFiltersBtn) {
      applyFiltersBtn.addEventListener('click', () => {
        if (this._custodyState.currentAccountId) {
          this._loadAndRenderSheet(this._custodyState.currentAccountId);
        }
      });
    }
    if (paymentSelect) {
      paymentSelect.addEventListener('change', () => {
        if (this._custodyState.currentAccountId) {
          this._loadAndRenderSheet(this._custodyState.currentAccountId);
        }
      });
    }
    if (searchInput) {
      searchInput.addEventListener('keydown', (e) => {
        if (e.key === 'Enter' && this._custodyState.currentAccountId) {
          e.preventDefault();
          this._loadAndRenderSheet(this._custodyState.currentAccountId);
        }
      });
    }
    if (resetFiltersBtn) {
      resetFiltersBtn.addEventListener('click', () => {
        this._resetSheetFilters();
        if (this._custodyState.currentAccountId) {
          this._loadAndRenderSheet(this._custodyState.currentAccountId);
        }
      });
    }

    // Confirmation modal
    const confirmClose = document.getElementById('custody-confirm-close');
    const confirmCancel = document.getElementById('custody-confirm-cancel');
    const confirmOk = document.getElementById('custody-confirm-ok');
    if (confirmClose) confirmClose.addEventListener('click', () => this._closeCustodyModal('custody-modal-confirm'));
    if (confirmCancel) confirmCancel.addEventListener('click', () => this._closeCustodyModal('custody-modal-confirm'));
    if (confirmOk) {
      confirmOk.addEventListener('click', async () => {
        const cb = this._custodyState?.confirmCallback;
        this._closeCustodyModal('custody-modal-confirm');
        if (typeof cb === 'function') {
          await cb();
        }
      });
    }
  };

  proto.checkCustodyCardVisibility = async function (explicitUser = null) {
    const card = document.getElementById('mgmt-card-custody');
    const tab = document.getElementById('tab-mgmt-custody');

    const hideAll = () => {
      if (card) card.style.display = 'none';
      if (tab) tab.style.display = 'none';
      if (this._custodyState) this._custodyState.authorized = false;
    };

    const token = (window.ChatApi && typeof ChatApi.getToken === 'function')
      ? ChatApi.getToken()
      : (sessionStorage.getItem('facestone_chat_jwt') || localStorage.getItem('facestone_chat_jwt') || '');
    if (!token || !window.ChatApi || typeof ChatApi.verifyCustodyAccess !== 'function') {
      hideAll();
      return false;
    }

    // Fast client hint check if user object was already supplied and clearly non-Rana
    const u = explicitUser
      || (typeof ChatApi.getCurrentUser === 'function' ? ChatApi.getCurrentUser() : null)
      || window.ChatState?.currentUser;
    if (u && u.username) {
      const uname = String(u.username).trim().toLowerCase();
      if (uname !== 'rana' && uname !== 'rana.mgmt') {
        hideAll();
        return false;
      }
    }

    try {
      const res = await ChatApi.verifyCustodyAccess();
      if (res && res.authorized === true) {
        if (card) card.style.display = '';
        if (tab) tab.style.display = '';
        if (this._custodyState) this._custodyState.authorized = true;
        return true;
      }
      hideAll();
      return false;
    } catch (_) {
      hideAll();
      return false;
    }
  };

  proto.showCustodyView = async function (route) {
    this.hideAllViews();
    const view = document.getElementById('mgmt-view-custody');
    if (!view) return;
    view.classList.add('active');
    view.style.display = 'block';

    // Update top nav active state
    document.querySelectorAll('.mgmt-nav-tab').forEach(t => t.classList.remove('active'));
    const tabCustody = document.getElementById('tab-mgmt-custody');
    if (tabCustody) tabCustody.classList.add('active');

    this._custodyState.currentRoute = route;

    const ok = await this.checkCustodyCardVisibility();
    const deniedBanner = document.getElementById('custody-denied-banner');
    const panelMain = document.getElementById('custody-panel-main');
    const panelFactory = document.getElementById('custody-panel-factory');
    const panelCompany = document.getElementById('custody-panel-company');
    const panelSheet = document.getElementById('custody-panel-sheet');

    [panelMain, panelFactory, panelCompany, panelSheet].forEach(p => {
      if (p) p.style.display = 'none';
    });

    if (!ok) {
      if (deniedBanner) deniedBanner.style.display = 'block';
      const titleEl = document.getElementById('custody-current-title');
      if (titleEl) titleEl.textContent = 'غير مصرح بالوصول';
      return;
    }
    if (deniedBanner) deniedBanner.style.display = 'none';

    if (route === '/management/custody/factory') {
      this._custodyState.currentSection = 'FACTORY';
      this._custodyState.currentAccountId = null;
      if (panelFactory) panelFactory.style.display = 'block';
      this._setCustodyBreadcrumb('العهدة / عهدة المصنع');
      await this._loadFactoryAccounts();
    } else if (route === '/management/custody/company') {
      this._custodyState.currentSection = 'COMPANY_PERSONAL';
      this._custodyState.currentAccountId = null;
      if (panelCompany) panelCompany.style.display = 'block';
      this._setCustodyBreadcrumb('العهدة / عهدة الشركة والمصروفات الشخصية');
      await this._loadCompanyAccounts();
    } else if (route.startsWith('/management/custody/sheet/')) {
      const idStr = route.replace('/management/custody/sheet/', '').trim();
      const accountId = parseInt(idStr, 10);
      if (!Number.isFinite(accountId) || accountId <= 0) {
        this.navigateTo('/management/custody');
        return;
      }
      this._custodyState.currentAccountId = accountId;
      if (panelSheet) panelSheet.style.display = 'block';
      this._resetSheetFilters();
      await this._loadAndRenderSheet(accountId);
    } else {
      this._custodyState.currentSection = null;
      this._custodyState.currentAccountId = null;
      if (panelMain) panelMain.style.display = 'block';
      this._setCustodyBreadcrumb('العهدة');
      await this._loadCustodyOverview();
    }
  };

  proto._setCustodyBreadcrumb = function (text) {
    const titleEl = document.getElementById('custody-current-title');
    if (titleEl) titleEl.textContent = text;
  };

  proto._loadCustodyOverview = async function () {
    try {
      const data = await ChatApi.getCustodyOverview();
      if (!data) return;
      const fAcc = document.getElementById('custody-main-factory-accounts');
      const fTot = document.getElementById('custody-main-factory-total');
      const cAcc = document.getElementById('custody-main-company-accounts');
      const cTot = document.getElementById('custody-main-company-total');
      if (fAcc && data.factory) fAcc.textContent = data.factory.accountsCount ?? 0;
      if (fTot && data.factory) fTot.textContent = formatMoneyEgp(data.factory.totalAmountSpent);
      if (cAcc && data.companyPersonal) cAcc.textContent = data.companyPersonal.accountsCount ?? 0;
      if (cTot && data.companyPersonal) cTot.textContent = formatMoneyEgp(data.companyPersonal.totalAmountSpent);
    } catch (err) {
      console.error('[Custody] Overview load failed:', err);
    }
  };

  proto._loadFactoryAccounts = async function () {
    const grid = document.getElementById('custody-factory-cards-grid');
    if (!grid) return;
    grid.innerHTML = '<div class="custody-empty-box">جاري تحميل بطاقات موظفي المصنع...</div>';
    try {
      const list = await ChatApi.getCustodyAccounts('FACTORY');
      this._renderOwnerCards(grid, list || [], false);
    } catch (err) {
      grid.innerHTML = `<div class="custody-empty-box" style="color:#b91c1c;">${escapeHtmlCustody(err.message || 'فشل تحميل الموظفين')}</div>`;
    }
  };

  proto._loadCompanyAccounts = async function () {
    const grid = document.getElementById('custody-company-cards-grid');
    if (!grid) return;
    grid.innerHTML = '<div class="custody-empty-box">جاري تحميل كشوف الشركة والمصروفات الشخصية...</div>';
    try {
      const list = await ChatApi.getCustodyAccounts('COMPANY_PERSONAL');
      this._renderOwnerCards(grid, list || [], true);
    } catch (err) {
      grid.innerHTML = `<div class="custody-empty-box" style="color:#b91c1c;">${escapeHtmlCustody(err.message || 'فشل تحميل الكشوف')}</div>`;
    }
  };

  proto._renderOwnerCards = function (container, accounts, isCompany) {
    if (!accounts.length) {
      container.innerHTML = '<div class="custody-empty-box">لا توجد بطاقات مسجلة حالياً.</div>';
      return;
    }

    container.innerHTML = accounts.map(acc => {
      const firstChar = escapeHtmlCustody((acc.ownerName || '؟').trim().charAt(0));
      const badgeText = isCompany ? 'الشركة والمصروفات الشخصية' : 'عهدة المصنع';
      const badgeStyle = isCompany
        ? 'background:#e0e7ff;color:#4338ca;'
        : 'background:#ccfbf1;color:#0f766e;';
      const latestText = acc.latestTransactionAt ? formatDisplayDateTime(acc.latestTransactionAt) : 'لا توجد حركات بعد';

      return `
        <div class="custody-owner-card ${isCompany ? 'company-owner' : ''}" data-account-id="${acc.id}" tabindex="0" role="button">
          <div class="custody-owner-card-top">
            <div style="display:flex;align-items:center;gap:12px;">
              <div class="custody-owner-avatar">${firstChar}</div>
              <div>
                <h4 class="custody-owner-name">${escapeHtmlCustody(acc.ownerName)}</h4>
                <span class="finance-nav-card-badge" style="${badgeStyle};font-size:0.7rem;padding:2px 8px;">${badgeText}</span>
              </div>
            </div>
          </div>
          <div class="custody-owner-stats">
            <div>
              <span class="custody-owner-stat-label">عدد الحركات</span>
              <span class="custody-owner-stat-val">${acc.totalTransactions ?? 0}</span>
            </div>
            <div>
              <span class="custody-owner-stat-label">إجمالي المنصرف</span>
              <span class="custody-owner-stat-val" style="color:#0f766e;">${formatMoneyEgp(acc.totalAmountSpent)}</span>
            </div>
          </div>
          <div style="display:flex;align-items:center;justify-content:space-between;font-size:0.78rem;color:#64748b;">
            <span>آخر حركة: ${latestText}</span>
            <span style="font-weight:800;color:#0284c7;">فتح الكشف ←</span>
          </div>
        </div>
      `;
    }).join('');

    container.querySelectorAll('.custody-owner-card').forEach(el => {
      el.addEventListener('click', () => {
        const id = el.getAttribute('data-account-id');
        if (id) this.navigateTo(`/management/custody/sheet/${id}`);
      });
    });
  };

  proto._resetSheetFilters = function () {
    const ids = [
      'custody-filter-history-date',
      'custody-filter-from-date',
      'custody-filter-to-date',
      'custody-filter-search'
    ];
    ids.forEach(id => {
      const el = document.getElementById(id);
      if (el) el.value = '';
    });
    const pm = document.getElementById('custody-filter-payment');
    if (pm) pm.value = 'ALL';
  };

  proto._loadAndRenderSheet = async function (accountId) {
    const container = document.getElementById('custody-daily-tables-container');
    if (container) {
      container.innerHTML = '<div class="custody-empty-box">جاري تحميل السجل المالي...</div>';
    }

    const params = {
      date: document.getElementById('custody-filter-history-date')?.value || '',
      fromDate: document.getElementById('custody-filter-from-date')?.value || '',
      toDate: document.getElementById('custody-filter-to-date')?.value || '',
      paymentMethod: document.getElementById('custody-filter-payment')?.value || 'ALL',
      search: document.getElementById('custody-filter-search')?.value || ''
    };

    try {
      const sheet = await ChatApi.getCustodyAccountSheet(accountId, params);
      this._custodyState.sheetData = sheet;
      this._custodyState.currentSection = sheet.account.sectionType;
      this._renderSheet(sheet, params.date);
    } catch (err) {
      if (container) {
        container.innerHTML = `<div class="custody-empty-box" style="color:#b91c1c;">${escapeHtmlCustody(err.message || 'فشل تحميل الكشف')}</div>`;
      }
    }
  };

  proto._renderSheet = function (sheet, selectedDateKey = '') {
    const acc = sheet.account || {};
    const isCompany = acc.sectionType === 'COMPANY_PERSONAL';
    const secLabel = isCompany ? 'عهدة الشركة والمصروفات الشخصية' : 'عهدة المصنع';

    this._setCustodyBreadcrumb(`العهدة / ${secLabel} / ${acc.ownerName || ''}`);

    const badgeEl = document.getElementById('custody-sheet-section-badge');
    if (badgeEl) {
      badgeEl.textContent = secLabel;
      badgeEl.style.cssText = isCompany
        ? 'background:#e0e7ff;color:#4338ca;margin-bottom:6px;display:inline-block;'
        : 'background:#ccfbf1;color:#0f766e;margin-bottom:6px;display:inline-block;';
    }
    const ownerTitle = document.getElementById('custody-sheet-owner-title');
    if (ownerTitle) ownerTitle.textContent = `كشف عهدة: ${acc.ownerName || ''}`;

    // Overall financial summary KPIs
    const elCount = document.getElementById('custody-sum-total-count');
    const elSpent = document.getElementById('custody-sum-total-spent');
    const elLatest = document.getElementById('custody-sum-latest-date');
    const elDays = document.getElementById('custody-sum-days-count');

    if (elCount) elCount.textContent = sheet.overallTotalTransactions ?? 0;
    if (elSpent) elSpent.textContent = formatMoneyEgp(sheet.overallTotalSpent);
    if (elLatest) elLatest.textContent = sheet.latestTransactionDate ? formatDisplayDateTime(sheet.latestTransactionDate) : 'لا توجد حركات';
    if (elDays) elDays.textContent = sheet.availableDatesCount ?? 0;

    // Historical dates dropdown
    const historySelect = document.getElementById('custody-filter-history-date');
    if (historySelect) {
      const dates = sheet.availableDates || [];
      historySelect.innerHTML = '<option value="">-- عرض كافة التواريخ --</option>' +
        dates.map(d => `<option value="${escapeHtmlCustody(d)}">${formatDisplayDateOnly(d)} (${escapeHtmlCustody(d)})</option>`).join('');
      if (selectedDateKey && dates.includes(selectedDateKey)) {
        historySelect.value = selectedDateKey;
      }
    }

    // Store transaction lookup for edit/delete
    const txMap = new Map();
    const dailyTables = sheet.dailyTables || [];
    dailyTables.forEach(day => {
      (day.transactions || []).forEach(tx => txMap.set(tx.id, tx));
    });
    this._custodyState.txMap = txMap;

    const container = document.getElementById('custody-daily-tables-container');
    if (!container) return;

    if (!dailyTables.length) {
      container.innerHTML = `
        <div class="custody-empty-box">
          لا توجد حركات مالية مسجلة مطابقة للعرض الحالي. اضغط على زر <b>+ إضافة حركة جديدة</b> لتسجيل أول حركة.
        </div>`;
      return;
    }

    container.innerHTML = dailyTables.map(day => {
      const rowsHtml = (day.transactions || []).map(tx => `
        <tr>
          <td style="white-space:nowrap;font-weight:600;">${formatDisplayDateTime(tx.transactionDateTime)}</td>
          <td>${escapeHtmlCustody(tx.recipientNumber || '—')}</td>
          <td style="font-weight:600;">${escapeHtmlCustody(tx.description)}</td>
          <td style="font-weight:800;color:#0f766e;white-space:nowrap;">${formatMoneyEgp(tx.amount)}</td>
          <td>${escapeHtmlCustody(tx.beneficiary)}</td>
          <td>${paymentBadgeHtml(tx.paymentMethod, tx.paymentMethodAr)}</td>
          <td>${escapeHtmlCustody(tx.notes || '—')}</td>
          <td style="white-space:nowrap;">
            <button type="button" class="custody-btn custody-btn-edit custody-btn-sm" data-custody-edit="${tx.id}">تعديل</button>
            <button type="button" class="custody-btn custody-btn-delete custody-btn-sm" data-custody-delete="${tx.id}">حذف</button>
          </td>
        </tr>
      `).join('');

      return `
        <div class="custody-daily-card" data-date-key="${escapeHtmlCustody(day.dateKey)}">
          <div class="custody-daily-header">
            <div class="custody-daily-date-title">
              <span>📅 ${escapeHtmlCustody(day.displayDate)}</span>
              ${day.dayNameAr ? `<span style="font-size:0.85rem;font-weight:600;color:#94a3b8;">(${escapeHtmlCustody(day.dayNameAr)})</span>` : ''}
            </div>
            <div class="custody-daily-meta">
              عدد الحركات: <b>${day.transactionsCount}</b> &nbsp;|&nbsp; إجمالي اليوم: <b style="color:#5eead4;">${formatMoneyEgp(day.dailyTotal)}</b>
            </div>
          </div>
          <div class="custody-table-wrap">
            <table class="custody-daily-table">
              <thead>
                <tr>
                  <th>تاريخ ووقت الحركة</th>
                  <th>رقم المستلم</th>
                  <th>البيان / وصف الحركة</th>
                  <th>المبلغ (EGP)</th>
                  <th>إلى / المستفيد</th>
                  <th>طريقة الدفع</th>
                  <th>ملاحظات</th>
                  <th>إجراءات</th>
                </tr>
              </thead>
              <tbody>
                ${rowsHtml}
              </tbody>
              <tfoot>
                <tr>
                  <td colspan="3">إجمالي اليوم (${escapeHtmlCustody(day.displayDate)})</td>
                  <td colspan="5">${formatMoneyEgp(day.dailyTotal)}</td>
                </tr>
              </tfoot>
            </table>
          </div>
        </div>
      `;
    }).join('');

    container.querySelectorAll('[data-custody-edit]').forEach(btn => {
      btn.addEventListener('click', () => {
        const txId = parseInt(btn.getAttribute('data-custody-edit'), 10);
        const tx = this._custodyState.txMap.get(txId);
        if (tx) this._openTransactionModal(tx);
      });
    });

    container.querySelectorAll('[data-custody-delete]').forEach(btn => {
      btn.addEventListener('click', () => {
        const txId = parseInt(btn.getAttribute('data-custody-delete'), 10);
        const tx = this._custodyState.txMap.get(txId);
        if (tx) this._confirmAndDeleteTransaction(tx);
      });
    });
  };

  proto._openAddEmployeeModal = function () {
    const err = document.getElementById('custody-add-emp-error');
    const inp = document.getElementById('custody-new-emp-name');
    const btn = document.getElementById('custody-submit-add-emp');
    if (err) { err.style.display = 'none'; err.textContent = ''; }
    if (inp) inp.value = '';
    if (btn) { btn.disabled = false; btn.textContent = 'حفظ الموظف'; }
    this._custodyState.isCreatingEmployee = false;
    this._openCustodyModal('custody-modal-add-emp');
    if (inp) inp.focus();
  };

  proto._submitAddEmployee = async function () {
    if (this._custodyState.isCreatingEmployee) return;

    const inp = document.getElementById('custody-new-emp-name');
    const err = document.getElementById('custody-add-emp-error');
    const btn = document.getElementById('custody-submit-add-emp');
    const name = (inp?.value || '').trim();

    if (!name) {
      if (err) { err.textContent = 'يرجى إدخال اسم الموظف.'; err.style.display = 'block'; }
      return;
    }

    this._custodyState.isCreatingEmployee = true;
    if (btn) { btn.disabled = true; btn.textContent = 'جاري الحفظ...'; }
    if (err) err.style.display = 'none';

    try {
      await ChatApi.createCustodyAccount('FACTORY', name);
      this._closeCustodyModal('custody-modal-add-emp');
      await this._loadFactoryAccounts();
    } catch (ex) {
      if (err) {
        err.textContent = ex.message || 'تعذر إضافة الموظف. تأكد من عدم تكرار الاسم.';
        err.style.display = 'block';
      }
    } finally {
      this._custodyState.isCreatingEmployee = false;
      if (btn) { btn.disabled = false; btn.textContent = 'حفظ الموظف'; }
    }
  };

  proto._openTransactionModal = function (txToEdit = null) {
    const err = document.getElementById('custody-tx-error');
    const titleEl = document.getElementById('custody-modal-tx-title');
    const editIdEl = document.getElementById('custody-tx-edit-id');
    const dateEl = document.getElementById('custody-tx-date');
    const timeEl = document.getElementById('custody-tx-time');
    const amtEl = document.getElementById('custody-tx-amount');
    const pmEl = document.getElementById('custody-tx-method');
    const recEl = document.getElementById('custody-tx-recipient');
    const benEl = document.getElementById('custody-tx-beneficiary');
    const descEl = document.getElementById('custody-tx-desc');
    const notesEl = document.getElementById('custody-tx-notes');
    const submitBtn = document.getElementById('custody-submit-tx-btn');

    if (err) { err.style.display = 'none'; err.textContent = ''; }
    this._custodyState.isSubmittingTx = false;
    this._custodyState.pendingClientRequestId = txToEdit ? null : generateClientRequestId();

    if (txToEdit) {
      if (titleEl) titleEl.textContent = 'تعديل الحركة المالية';
      if (editIdEl) editIdEl.value = String(txToEdit.id);
      if (submitBtn) { submitBtn.disabled = false; submitBtn.textContent = 'حفظ التعديل'; }

      const dt = new Date(txToEdit.transactionDateTime);
      const yyyy = dt.getFullYear();
      const mm = String(dt.getMonth() + 1).padStart(2, '0');
      const dd = String(dt.getDate()).padStart(2, '0');
      const hh = String(dt.getHours()).padStart(2, '0');
      const mi = String(dt.getMinutes()).padStart(2, '0');

      if (dateEl) dateEl.value = `${yyyy}-${mm}-${dd}`;
      if (timeEl) timeEl.value = `${hh}:${mi}`;
      if (amtEl) amtEl.value = Number(txToEdit.amount).toFixed(2);
      if (pmEl) pmEl.value = txToEdit.paymentMethod || '';
      if (recEl) recEl.value = txToEdit.recipientNumber || '';
      if (benEl) benEl.value = txToEdit.beneficiary || '';
      if (descEl) descEl.value = txToEdit.description || '';
      if (notesEl) notesEl.value = txToEdit.notes || '';
    } else {
      if (titleEl) titleEl.textContent = 'إضافة حركة جديدة';
      if (editIdEl) editIdEl.value = '';
      if (submitBtn) { submitBtn.disabled = false; submitBtn.textContent = 'حفظ الحركة'; }

      const now = new Date();
      if (dateEl) dateEl.value = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
      if (timeEl) timeEl.value = `${String(now.getHours()).padStart(2, '0')}:${String(now.getMinutes()).padStart(2, '0')}`;
      if (amtEl) amtEl.value = '';
      if (pmEl) pmEl.value = '';
      if (recEl) recEl.value = '';
      if (benEl) benEl.value = '';
      if (descEl) descEl.value = '';
      if (notesEl) notesEl.value = '';
    }

    this._openCustodyModal('custody-modal-tx');
  };

  proto._handleTransactionFormSubmit = async function () {
    if (this._custodyState.isSubmittingTx) return;

    const err = document.getElementById('custody-tx-error');
    const editId = (document.getElementById('custody-tx-edit-id')?.value || '').trim();
    const dateVal = document.getElementById('custody-tx-date')?.value || '';
    const timeVal = document.getElementById('custody-tx-time')?.value || '';
    const amountRaw = document.getElementById('custody-tx-amount')?.value || '';
    const pmVal = document.getElementById('custody-tx-method')?.value || '';
    const recVal = (document.getElementById('custody-tx-recipient')?.value || '').trim();
    const benVal = (document.getElementById('custody-tx-beneficiary')?.value || '').trim();
    const descVal = (document.getElementById('custody-tx-desc')?.value || '').trim();
    const notesVal = (document.getElementById('custody-tx-notes')?.value || '').trim();

    const showErr = (msg) => {
      if (err) { err.textContent = msg; err.style.display = 'block'; }
    };

    if (!dateVal || !timeVal) return showErr('يرجى تحديد تاريخ ووقت الحركة.');
    const amountNum = Number(amountRaw);
    if (!Number.isFinite(amountNum) || amountNum <= 0) return showErr('يجب أن يكون المبلغ رقماً أكبر من صفر.');
    if (!pmVal) return showErr('يرجى اختيار طريقة الدفع.');
    if (!benVal) return showErr('يرجى إدخال اسم المستفيد / الجهة.');
    if (!descVal) return showErr('يرجى إدخال البيان / وصف الحركة.');

    const payload = {
      transactionDateTime: `${dateVal}T${timeVal}:00`,
      recipientNumber: recVal || null,
      description: descVal,
      amount: Math.round(amountNum * 100) / 100,
      beneficiary: benVal,
      paymentMethod: pmVal,
      notes: notesVal || null,
      clientRequestId: editId ? null : this._custodyState.pendingClientRequestId
    };

    if (editId) {
      const txId = parseInt(editId, 10);
      this._openCustodyConfirm(
        'تأكيد تعديل الحركة المالية',
        `هل أنت متأكد من حفظ التعديلات على هذه الحركة بمبلغ ${formatMoneyEgp(payload.amount)}؟ سيتم تحديث إجمالي اليوم والإجمالي الكلي تلقائياً.`,
        async () => {
          await this._executeSaveTransaction(txId, payload);
        }
      );
      return;
    }

    await this._executeSaveTransaction(null, payload);
  };

  proto._executeSaveTransaction = async function (txIdToEdit, payload) {
    if (this._custodyState.isSubmittingTx) return;
    const submitBtn = document.getElementById('custody-submit-tx-btn');
    const err = document.getElementById('custody-tx-error');

    this._custodyState.isSubmittingTx = true;
    if (submitBtn) {
      submitBtn.disabled = true;
      submitBtn.textContent = 'جاري الحفظ...';
    }
    if (err) err.style.display = 'none';

    try {
      if (txIdToEdit) {
        await ChatApi.updateCustodyTransaction(txIdToEdit, payload);
      } else {
        await ChatApi.createCustodyTransaction(this._custodyState.currentAccountId, payload);
      }
      this._closeCustodyModal('custody-modal-tx');
      await this._loadAndRenderSheet(this._custodyState.currentAccountId);
    } catch (ex) {
      if (err) {
        err.textContent = ex.message || 'تعذر حفظ الحركة المالية.';
        err.style.display = 'block';
      }
    } finally {
      this._custodyState.isSubmittingTx = false;
      if (submitBtn) {
        submitBtn.disabled = false;
        submitBtn.textContent = txIdToEdit ? 'حفظ التعديل' : 'حفظ الحركة';
      }
    }
  };

  proto._confirmAndDeleteTransaction = function (tx) {
    this._openCustodyConfirm(
      'تأكيد حذف الحركة المالية',
      `هل أنت متأكد من حذف حركة "${tx.description}" بتاريخ ${formatDisplayDateTime(tx.transactionDateTime)} بمبلغ ${formatMoneyEgp(tx.amount)}؟`,
      async () => {
        try {
          await ChatApi.deleteCustodyTransaction(tx.id);
          await this._loadAndRenderSheet(this._custodyState.currentAccountId);
        } catch (ex) {
          alert(ex.message || 'تعذر حذف الحركة المالية.');
        }
      }
    );
  };

  proto._openCustodyConfirm = function (title, message, onConfirm) {
    const titleEl = document.getElementById('custody-confirm-title');
    const msgEl = document.getElementById('custody-confirm-message');
    if (titleEl) titleEl.textContent = title;
    if (msgEl) msgEl.textContent = message;
    this._custodyState.confirmCallback = onConfirm;
    this._openCustodyModal('custody-modal-confirm');
  };

  proto._openCustodyModal = function (id) {
    const el = document.getElementById(id);
    if (el) el.classList.add('open');
  };

  proto._closeCustodyModal = function (id) {
    const el = document.getElementById(id);
    if (el) el.classList.remove('open');
  };

  // Wrap updateUserBadge so Rana login/logout updates Custody card visibility immediately
  const originalUpdateUserBadge = proto.updateUserBadge;
  proto.updateUserBadge = function (user) {
    if (typeof originalUpdateUserBadge === 'function') {
      originalUpdateUserBadge.call(this, user);
    }
    if (typeof this.checkCustodyCardVisibility === 'function') {
      this.checkCustodyCardVisibility(user);
    }
  };

  // Wrap showLandingHub so opening Management hub from /departments after SPA login always verifies Rana visibility
  const originalShowLandingHub = proto.showLandingHub;
  proto.showLandingHub = function () {
    if (typeof originalShowLandingHub === 'function') {
      originalShowLandingHub.call(this);
    }
    if (typeof this.checkCustodyCardVisibility === 'function') {
      this.checkCustodyCardVisibility();
    }
  };

  // Initialize custody module immediately on singleton ManagementApp
  app.initCustodyModule();
  app.checkCustodyCardVisibility();
})();
