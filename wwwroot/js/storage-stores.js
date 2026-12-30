/**
 * Mechanical Store (المخزن الميكانيكي) & Electrical Store (المخزن الكهربائي)
 * Independent quantity-based inventories supporting:
 *   1. Temporary Borrowing (استعارة مؤقتة -> BorrowedQuantity -> Full/Partial Returns -> Overdue tracking)
 *   2. Permanent Use (استخدام دائم / لن يتم إرجاعه -> Permanently Issued Quantity -> no return)
 *   3. Stock Adjustments + Employee Borrowing Details + History per store.
 */
(function () {
  'use strict';

  const app = window.StorageApp;
  if (!app) {
    console.error('[StorageStores] window.StorageApp not found.');
    return;
  }

  const proto = Object.getPrototypeOf(app);

  function newReqId() {
    if (window.crypto && typeof window.crypto.randomUUID === 'function') {
      return window.crypto.randomUUID();
    }
    return 'st-' + Date.now() + '-' + Math.random().toString(36).slice(2, 11);
  }

  function fmtQty(v) {
    const num = Number(v || 0);
    return Number.isInteger(num) ? String(num) : num.toFixed(2);
  }

  function fmtDateOnly(iso) {
    if (!iso) return '—';
    const d = new Date(iso);
    if (isNaN(d.getTime())) return String(iso).slice(0, 10);
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }

  function fmtTimeOnly(iso) {
    if (!iso) return '—';
    const d = new Date(iso);
    if (isNaN(d.getTime())) return String(iso).slice(11, 16) || '—';
    return d.toLocaleTimeString('ar-EG', { hour: '2-digit', minute: '2-digit' });
  }

  function normalizeArabicSearch(raw) {
    return String(raw || '')
      .trim()
      .replace(/\s+/g, ' ')
      .replace(/[أإآ]/g, 'ا')
      .replace(/ة/g, 'ه')
      .replace(/ى/g, 'ي')
      .toLowerCase();
  }

  function parseEmployeeSelectionKey(key) {
    const k = String(key || '').trim();
    if (!k) return { type: 'NONE', storeEmployeeId: null, userId: null };
    if (k === '__MANUAL__') return { type: 'MANUAL', storeEmployeeId: null, userId: null };
    if (k.startsWith('emp:')) {
      const id = Number(k.slice(4));
      return { type: 'DIRECTORY', storeEmployeeId: Number.isFinite(id) && id > 0 ? id : null, userId: null };
    }
    if (k.startsWith('usr:')) {
      return { type: 'USER', storeEmployeeId: null, userId: k.slice(4) || null };
    }
    // Backward compatibility if a raw Guid is encountered
    return { type: 'USER', storeEmployeeId: null, userId: k };
  }

  function statusBadgeHtml(status, statusAr) {
    const map = {
      BORROWED: { bg: '#EDE9FE', color: '#6D28D9', border: '#DDD6FE' },
      PARTIALLY_RETURNED: { bg: '#E0F2FE', color: '#0369A1', border: '#BAE6FD' },
      RETURNED: { bg: '#DCFCE7', color: '#15803D', border: '#BBF7D0' },
      OVERDUE: { bg: '#FEE2E2', color: '#B91C1C', border: '#FECACA' },
      PERMANENTLY_ISSUED: { bg: '#FEF3C7', color: '#B45309', border: '#FDE68A' }
    };
    const st = map[status] || map.PERMANENTLY_ISSUED;
    return `<span class="storage-badge" style="background:${st.bg};color:${st.color};border:1px solid ${st.border};font-weight:800;">${statusAr || status}</span>`;
  }

  proto.bindStoreEvents = function () {
    if (this.storeEventsBound) return;
    this.storeEventsBound = true;

    // Tab switching inside active store view
    document.querySelectorAll('.storage-store-tab-btn').forEach(btn => {
      btn.addEventListener('click', () => {
        const tab = btn.getAttribute('data-store-tab');
        if (tab) this.switchStoreTab(tab);
      });
    });

    // Inventory filters
    document.getElementById('btn-store-refresh-inv')?.addEventListener('click', () => this.loadStoreInventory());
    document.getElementById('store-inv-stock-filter')?.addEventListener('change', () => this.loadStoreInventory());
    let invTimer = null;
    document.getElementById('store-inv-search')?.addEventListener('input', () => {
      clearTimeout(invTimer);
      invTimer = setTimeout(() => this.loadStoreInventory(), 280);
    });

    // Issue/Borrow History filters
    document.getElementById('btn-store-refresh-issues')?.addEventListener('click', () => this.loadStoreIssues());
    document.getElementById('store-issue-filter-type')?.addEventListener('change', () => this.loadStoreIssues());
    document.getElementById('store-issue-filter-status')?.addEventListener('change', () => this.loadStoreIssues());
    document.getElementById('store-issue-filter-item')?.addEventListener('change', () => this.loadStoreIssues());
    document.getElementById('store-issue-filter-emp')?.addEventListener('change', () => this.loadStoreIssues());
    document.getElementById('store-issue-filter-from')?.addEventListener('change', () => this.loadStoreIssues());
    document.getElementById('store-issue-filter-to')?.addEventListener('change', () => this.loadStoreIssues());
    let issTimer = null;
    document.getElementById('store-issue-filter-search')?.addEventListener('input', () => {
      clearTimeout(issTimer);
      issTimer = setTimeout(() => this.loadStoreIssues(), 280);
    });

    // Employee Borrowing Details filters
    document.getElementById('btn-store-refresh-emp-borrows')?.addEventListener('click', () => this.loadEmployeeBorrows());
    document.getElementById('store-emp-borrow-filter')?.addEventListener('change', () => this.loadEmployeeBorrows());
    let ebTimer = null;
    document.getElementById('store-emp-borrow-search')?.addEventListener('input', () => {
      clearTimeout(ebTimer);
      ebTimer = setTimeout(() => this.loadEmployeeBorrows(), 280);
    });

    // Adjustment History filters
    document.getElementById('btn-store-refresh-adj')?.addEventListener('click', () => this.loadStoreAdjustments());
    document.getElementById('store-adj-filter-type')?.addEventListener('change', () => this.loadStoreAdjustments());
    let adjTimer = null;
    document.getElementById('store-adj-filter-search')?.addEventListener('input', () => {
      clearTimeout(adjTimer);
      adjTimer = setTimeout(() => this.loadStoreAdjustments(), 280);
    });

    // Condition History filters (Motors)
    document.getElementById('btn-store-refresh-cond')?.addEventListener('click', () => this.loadStoreConditionHistory());
    document.getElementById('store-cond-filter-item')?.addEventListener('change', () => this.loadStoreConditionHistory());
    let condTimer = null;
    document.getElementById('store-cond-filter-search')?.addEventListener('input', () => {
      clearTimeout(condTimer);
      condTimer = setTimeout(() => this.loadStoreConditionHistory(), 280);
    });

    // Add Item modal
    document.getElementById('btn-open-store-add-item')?.addEventListener('click', () => this.openStoreAddItemModal());
    document.getElementById('btn-close-store-add-item')?.addEventListener('click', () => this.closeStoreModal('storage-store-add-item-modal'));
    document.getElementById('btn-cancel-store-add-item')?.addEventListener('click', () => this.closeStoreModal('storage-store-add-item-modal'));
    document.getElementById('store-add-item-form')?.addEventListener('submit', (e) => {
      e.preventDefault();
      this.submitStoreAddItem();
    });

    // Issue / Borrow side slider & two-step confirmation
    document.getElementById('btn-close-store-issue')?.addEventListener('click', () => this.closeStoreModal('storage-store-issue-modal'));
    document.getElementById('btn-cancel-store-issue')?.addEventListener('click', () => this.closeStoreModal('storage-store-issue-modal'));
    document.getElementById('btn-back-store-issue-edit')?.addEventListener('click', () => this._setStoreIssueStep('FORM'));
    document.getElementById('btn-approve-store-issue')?.addEventListener('click', () => this.approveStoreIssue());
    document.getElementById('store-issue-type')?.addEventListener('change', () => this._toggleExpectedReturnVisibility());
    document.getElementById('store-issue-emp-select')?.addEventListener('change', () => this._toggleManualEmployeeVisibility());
    this._bindStoreEmployeeComboboxEvents();
    document.getElementById('store-issue-form')?.addEventListener('submit', (e) => {
      e.preventDefault();
      this.proceedStoreIssueConfirmation();
    });
    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') {
        const m = document.getElementById('storage-store-issue-modal');
        if (m && m.classList.contains('open')) {
          this.closeStoreModal('storage-store-issue-modal');
        }
      }
    });

    // Return Borrowed Item modal
    document.getElementById('btn-close-store-return')?.addEventListener('click', () => this.closeStoreModal('storage-store-return-modal'));
    document.getElementById('btn-cancel-store-return')?.addEventListener('click', () => this.closeStoreModal('storage-store-return-modal'));
    document.getElementById('store-return-form')?.addEventListener('submit', (e) => {
      e.preventDefault();
      this.submitStoreReturn();
    });

    // Adjustment modal
    document.getElementById('btn-close-store-adj')?.addEventListener('click', () => this.closeStoreModal('storage-store-adjust-modal'));
    document.getElementById('btn-cancel-store-adj')?.addEventListener('click', () => this.closeStoreModal('storage-store-adjust-modal'));
    document.getElementById('store-adj-type')?.addEventListener('change', () => {
      const val = document.getElementById('store-adj-type')?.value;
      const dirWrap = document.getElementById('store-adj-direction-wrap');
      if (dirWrap) dirWrap.style.display = val === 'PHYSICAL_CORRECTION' ? 'block' : 'none';
    });
    document.getElementById('store-adjust-form')?.addEventListener('submit', (e) => {
      e.preventDefault();
      this.submitStoreAdjustment();
    });

    // Edit Item modal
    document.getElementById('btn-close-store-edit')?.addEventListener('click', () => this.closeStoreModal('storage-store-edit-modal'));
    document.getElementById('btn-cancel-store-edit')?.addEventListener('click', () => this.closeStoreModal('storage-store-edit-modal'));
    document.getElementById('store-edit-item-form')?.addEventListener('submit', (e) => {
      e.preventDefault();
      this.submitStoreEditItem();
    });

    // Condition Update modal (Motors)
    document.getElementById('btn-close-store-cond')?.addEventListener('click', () => this.closeStoreModal('storage-store-condition-modal'));
    document.getElementById('btn-cancel-store-cond')?.addEventListener('click', () => this.closeStoreModal('storage-store-condition-modal'));
    document.getElementById('store-condition-form')?.addEventListener('submit', (e) => {
      e.preventDefault();
      this.submitStoreConditionUpdate();
    });

    // Backdrop click close
    ['storage-store-add-item-modal', 'storage-store-issue-modal', 'storage-store-return-modal', 'storage-store-adjust-modal', 'storage-store-edit-modal', 'storage-store-condition-modal'].forEach(id => {
      const el = document.getElementById(id);
      el?.addEventListener('click', (e) => {
        if (e.target === el) this.closeStoreModal(id);
      });
    });

    // Inventory row actions delegation (standard + Motors Working + Motors Broken tables)
    ['store-inventory-tbody', 'motors-working-tbody', 'motors-broken-tbody'].forEach(tbId => {
      document.getElementById(tbId)?.addEventListener('click', (e) => {
        const btn = e.target.closest('button[data-store-action]');
        if (!btn) return;
        const itemId = Number(btn.getAttribute('data-item-id'));
        const action = btn.getAttribute('data-store-action');
        if (!itemId) return;
        if (action === 'issue') this.openStoreIssueModal(itemId);
        else if (action === 'adjust') this.openStoreAdjustModal(itemId);
        else if (action === 'edit') this.openStoreEditModal(itemId);
        else if (action === 'condition') this.openStoreConditionModal(itemId);
        else if (action === 'cond-history') {
          this.switchStoreTab('condition-history');
          const sel = document.getElementById('store-cond-filter-item');
          if (sel) sel.value = String(itemId);
          this.loadStoreConditionHistory();
        }
      });
    });

    // Return action delegation on Issues History & Employee Borrowing tables
    ['store-issues-tbody', 'store-emp-borrows-tbody'].forEach(tbId => {
      document.getElementById(tbId)?.addEventListener('click', (e) => {
        const btn = e.target.closest('button[data-return-issue-id]');
        if (!btn) return;
        const issueId = Number(btn.getAttribute('data-return-issue-id'));
        if (issueId) this.openStoreReturnModal(issueId);
      });
    });
  };

  proto._toggleExpectedReturnVisibility = function () {
    const type = document.getElementById('store-issue-type')?.value || 'BORROW';
    const wrap = document.getElementById('store-issue-expected-return-wrap');
    const input = document.getElementById('store-issue-expected-return');
    const isBorrow = type === 'BORROW';
    if (wrap) wrap.style.display = isBorrow ? 'block' : 'none';
    if (input) input.required = false; // Optional even for temporary borrowing
  };

  proto._toggleManualEmployeeVisibility = function () {
    const selVal = document.getElementById('store-issue-emp-select')?.value || '';
    const wrap = document.getElementById('store-issue-emp-manual-wrap');
    const input = document.getElementById('store-issue-emp-manual');
    const isManual = selVal === '__MANUAL__';
    if (wrap) wrap.style.display = isManual ? 'block' : 'none';
    if (input) {
      input.required = isManual;
      if (!isManual) input.value = '';
    }
  };

  proto.closeStoreModal = function (id) {
    const el = document.getElementById(id);
    if (!el) return;
    if (id === 'storage-store-issue-modal') {
      el.classList.remove('open');
      this._closeStoreEmpDropdown?.();
      this._pendingStoreIssuePayload = null;
      this._storeIssueStep = 'FORM';
      clearTimeout(this._storeIssueCloseTimer);
      this._storeIssueCloseTimer = setTimeout(() => {
        if (!el.classList.contains('open')) {
          el.style.display = 'none';
        }
      }, 240);
      return;
    }
    el.style.display = 'none';
  };

  proto._setStoreIssueStep = function (step) {
    const isConfirm = step === 'CONFIRM';
    this._storeIssueStep = isConfirm ? 'CONFIRM' : 'FORM';

    const formWrap = document.getElementById('store-issue-step-form');
    const confirmWrap = document.getElementById('store-issue-step-confirm');
    const footerForm = document.getElementById('store-issue-footer-form');
    const footerConfirm = document.getElementById('store-issue-footer-confirm');
    const ind1 = document.getElementById('store-issue-step-ind-1');
    const ind2 = document.getElementById('store-issue-step-ind-2');
    const bodyEl = document.querySelector('#storage-store-issue-modal .store-issue-drawer-body');

    if (formWrap) formWrap.style.display = isConfirm ? 'none' : 'block';
    if (confirmWrap) confirmWrap.style.display = isConfirm ? 'block' : 'none';
    if (footerForm) footerForm.style.display = isConfirm ? 'none' : 'flex';
    if (footerConfirm) footerConfirm.style.display = isConfirm ? 'flex' : 'none';

    if (ind1) {
      ind1.classList.toggle('is-active', !isConfirm);
      ind1.classList.toggle('is-done', isConfirm);
    }
    if (ind2) {
      ind2.classList.toggle('is-active', isConfirm);
      ind2.classList.remove('is-done');
    }

    const errBox = document.getElementById('store-issue-confirm-error');
    if (errBox && !isConfirm) {
      errBox.style.display = 'none';
      errBox.textContent = '';
    }

    if (bodyEl) bodyEl.scrollTop = 0;
  };

  proto.loadStoreHubBadges = async function () {
    try {
      const res = await ChatApi.getWarehouseStoresOverview();
      if (!res || !res.success || !res.data) return;
      const mechEl = document.getElementById('hub-mech-count-badge');
      const elecEl = document.getElementById('hub-elec-count-badge');
      const motorsEl = document.getElementById('hub-motors-count-badge');
      if (mechEl && res.data.mechanical) {
        mechEl.textContent = `${res.data.mechanical.itemsCount} صنف • متاح ${fmtQty(res.data.mechanical.sumAvailableQuantity)}`;
      }
      if (elecEl && res.data.electrical) {
        elecEl.textContent = `${res.data.electrical.itemsCount} صنف • متاح ${fmtQty(res.data.electrical.sumAvailableQuantity)}`;
      }
      if (motorsEl && res.data.motors) {
        motorsEl.textContent = `سليم ${res.data.motors.workingItemsCount} • عطلان ${res.data.motors.brokenItemsCount}`;
      }
    } catch (_) { /* ignore non-critical badge refresh */ }
  };

  proto.loadStorePermissions = async function () {
    const cu = (window.ChatApi && typeof window.ChatApi.getCurrentUser === 'function') ? window.ChatApi.getCurrentUser() : null;
    const localRole = String(cu?.role || '').trim().toUpperCase();
    const localManager = localRole === 'STORAGE_MANAGER' || localRole === 'STORAGEMANAGER' || localRole === 'STORAGE MANAGER';
    try {
      const res = await ChatApi.getWarehouseStoresPermissions();
      if (res && res.success && res.data && typeof res.data.canManage === 'boolean') {
        this.canManageStores = res.data.canManage;
      } else {
        this.canManageStores = localManager;
      }
    } catch (_) {
      this.canManageStores = localManager;
    }
    this._storePermissionsLoaded = true;
    const addBtn = document.getElementById('btn-open-store-add-item');
    if (addBtn) addBtn.style.display = this.canManageStores ? 'inline-flex' : 'none';
  };

  proto._bindStoreEmployeeComboboxEvents = function () {
    const searchInput = document.getElementById('store-issue-emp-search');
    const toggleBtn = document.getElementById('btn-toggle-store-issue-emp');
    const clearBtn = document.getElementById('btn-clear-store-issue-emp');
    const listEl = document.getElementById('store-issue-emp-dropdown-list');
    const combobox = document.getElementById('store-issue-emp-combobox');

    if (!searchInput || !listEl) return;

    searchInput.addEventListener('focus', () => {
      this._openStoreEmpDropdown(this._selectedIssueEmpKey ? '' : searchInput.value);
    });

    searchInput.addEventListener('input', () => {
      const selEl = document.getElementById('store-issue-emp-select');
      const selectedObj = this._findStoreEmployeeByKey(this._selectedIssueEmpKey);
      const val = searchInput.value;
      if (this._selectedIssueEmpKey && (!selectedObj || val.trim() !== selectedObj.fullName)) {
        this._selectedIssueEmpKey = '';
        if (selEl) selEl.value = '';
        this._toggleManualEmployeeVisibility();
      }
      if (clearBtn) clearBtn.style.display = val.length > 0 ? 'inline-flex' : 'none';
      this._highlightedEmpIdx = -1;
      this._openStoreEmpDropdown(val);
    });

    searchInput.addEventListener('keydown', (e) => {
      const dd = document.getElementById('store-issue-emp-dropdown');
      const isOpen = dd && dd.style.display !== 'none';
      const opts = Array.from(listEl.querySelectorAll('.store-emp-option'));
      if (e.key === 'ArrowDown') {
        e.preventDefault();
        if (!isOpen) {
          this._openStoreEmpDropdown(this._selectedIssueEmpKey ? '' : searchInput.value);
          return;
        }
        if (opts.length > 0) {
          this._highlightedEmpIdx = Math.min(opts.length - 1, (this._highlightedEmpIdx ?? -1) + 1);
          this._applyEmpHighlight(opts);
        }
      } else if (e.key === 'ArrowUp') {
        e.preventDefault();
        if (opts.length > 0) {
          this._highlightedEmpIdx = Math.max(0, (this._highlightedEmpIdx ?? 0) - 1);
          this._applyEmpHighlight(opts);
        }
      } else if (e.key === 'Enter' && isOpen) {
        e.preventDefault();
        const target = (this._highlightedEmpIdx >= 0 && opts[this._highlightedEmpIdx])
          ? opts[this._highlightedEmpIdx]
          : opts[0];
        if (target) {
          const k = target.getAttribute('data-emp-key');
          if (k) this._selectStoreIssueEmployee(k);
        }
      } else if (e.key === 'Escape' && isOpen) {
        e.stopPropagation();
        this._closeStoreEmpDropdown();
      }
    });

    toggleBtn?.addEventListener('click', (e) => {
      e.preventDefault();
      e.stopPropagation();
      const dd = document.getElementById('store-issue-emp-dropdown');
      if (dd && dd.style.display !== 'none') {
        this._closeStoreEmpDropdown();
      } else {
        this._openStoreEmpDropdown('');
        searchInput.focus();
      }
    });

    clearBtn?.addEventListener('click', (e) => {
      e.preventDefault();
      e.stopPropagation();
      this._selectedIssueEmpKey = '';
      const selEl = document.getElementById('store-issue-emp-select');
      if (selEl) selEl.value = '';
      searchInput.value = '';
      clearBtn.style.display = 'none';
      this._toggleManualEmployeeVisibility();
      this._openStoreEmpDropdown('');
      searchInput.focus();
    });

    listEl.addEventListener('mousedown', (e) => {
      // Prevent input blur before click fires
      e.preventDefault();
    });

    listEl.addEventListener('click', (e) => {
      const btn = e.target.closest('.store-emp-option');
      if (!btn) return;
      const k = btn.getAttribute('data-emp-key');
      if (k) this._selectStoreIssueEmployee(k);
    });

    document.addEventListener('click', (e) => {
      if (combobox && !combobox.contains(e.target)) {
        this._closeStoreEmpDropdown();
      }
    });
  };

  proto._applyEmpHighlight = function (opts) {
    opts.forEach((el, idx) => {
      el.classList.toggle('is-highlighted', idx === this._highlightedEmpIdx);
    });
    const active = opts[this._highlightedEmpIdx];
    if (active && typeof active.scrollIntoView === 'function') {
      active.scrollIntoView({ block: 'nearest' });
    }
  };

  proto._findStoreEmployeeByKey = function (key) {
    if (!key) return null;
    if (key === '__MANUAL__') return { selectionKey: '__MANUAL__', fullName: 'إدخال اسم موظف يدوياً' };
    return (this.storeEmployees || []).find(u => u.selectionKey === key) || null;
  };

  proto._openStoreEmpDropdown = function (queryText = '') {
    const dd = document.getElementById('store-issue-emp-dropdown');
    const searchInput = document.getElementById('store-issue-emp-search');
    if (!dd) return;
    this._renderStoreEmpDropdown(queryText);
    dd.style.display = 'block';
    if (searchInput) searchInput.setAttribute('aria-expanded', 'true');
  };

  proto._closeStoreEmpDropdown = function () {
    const dd = document.getElementById('store-issue-emp-dropdown');
    const searchInput = document.getElementById('store-issue-emp-search');
    if (dd) dd.style.display = 'none';
    if (searchInput) searchInput.setAttribute('aria-expanded', 'false');
    this._highlightedEmpIdx = -1;
  };

  proto._renderStoreEmpDropdown = function (queryText = '') {
    const listEl = document.getElementById('store-issue-emp-dropdown-list');
    const metaEl = document.getElementById('store-issue-emp-count-meta');
    if (!listEl) return;

    const all = Array.isArray(this.storeEmployees) ? this.storeEmployees : [];
    const normQ = normalizeArabicSearch(queryText);
    const filtered = normQ
      ? all.filter(u => {
          const nameNorm = normalizeArabicSearch(u.fullName);
          const deptNorm = normalizeArabicSearch(u.department || '');
          return nameNorm.includes(normQ) || deptNorm.includes(normQ);
        })
      : all;

    if (metaEl) {
      metaEl.textContent = normQ
        ? `نتائج البحث: ${filtered.length} من أصل ${all.length} موظف`
        : `قائمة الموظفين المتاحة (${all.length} موظف)`;
    }

    let html = '';
    if (filtered.length === 0) {
      html += '<div class="store-emp-empty">لا توجد نتائج مطابقة للبحث.</div>';
    } else {
      html += filtered.map(u => {
        const isSelected = this._selectedIssueEmpKey === u.selectionKey;
        const metaTxt = u.department ? this.escapeHtml(u.department) : '';
        return `
          <button type="button" role="option" aria-selected="${isSelected ? 'true' : 'false'}"
                  class="store-emp-option ${isSelected ? 'is-selected' : ''}"
                  data-emp-key="${this.escapeHtml(u.selectionKey)}">
            <span class="store-emp-option-name">${this.escapeHtml(u.fullName)}</span>
            ${metaTxt ? `<span class="store-emp-option-meta">${metaTxt}</span>` : ''}
          </button>
        `;
      }).join('');
    }

    const isManualSelected = this._selectedIssueEmpKey === '__MANUAL__';
    html += `
      <button type="button" role="option" aria-selected="${isManualSelected ? 'true' : 'false'}"
              class="store-emp-option store-emp-option-manual ${isManualSelected ? 'is-selected' : ''}"
              data-emp-key="__MANUAL__">
        <span class="store-emp-option-name">+ إدخال اسم موظف يدوياً</span>
      </button>
    `;

    listEl.innerHTML = html;
  };

  proto._selectStoreIssueEmployee = function (selectionKey) {
    const selEl = document.getElementById('store-issue-emp-select');
    const searchInput = document.getElementById('store-issue-emp-search');
    const clearBtn = document.getElementById('btn-clear-store-issue-emp');
    const errEl = document.getElementById('err-store-issue-emp');

    this._selectedIssueEmpKey = selectionKey || '';
    if (selEl) selEl.value = this._selectedIssueEmpKey;
    if (errEl) errEl.textContent = '';

    const emp = this._findStoreEmployeeByKey(selectionKey);
    if (searchInput) {
      searchInput.value = selectionKey === '__MANUAL__'
        ? 'إدخال اسم موظف يدوياً'
        : (emp?.fullName || '');
    }
    if (clearBtn) {
      clearBtn.style.display = selectionKey ? 'inline-flex' : 'none';
    }

    this._toggleManualEmployeeVisibility();
    this._closeStoreEmpDropdown();
    if (selectionKey === '__MANUAL__') {
      document.getElementById('store-issue-emp-manual')?.focus();
    }
  };

  proto.loadStoreEmployees = async function () {
    try {
      const res = await ChatApi.getWarehouseStoreEmployees();
      if (res && res.success && Array.isArray(res.data)) {
        this.storeEmployees = res.data.map(u => ({
          ...u,
          selectionKey: u.selectionKey || (u.storeEmployeeId ? `emp:${u.storeEmployeeId}` : `usr:${u.userId || u.id}`)
        }));

        const buildLabel = (u) => u.department
          ? `${this.escapeHtml(u.fullName)} (${this.escapeHtml(u.department)})`
          : this.escapeHtml(u.fullName);

        const empOptions = '<option value="">-- اختر الموظف --</option>' +
          this.storeEmployees.map(u => `<option value="${this.escapeHtml(u.selectionKey)}">${buildLabel(u)}</option>`).join('') +
          '<option value="__MANUAL__">-- إدخال اسم موظف يدوياً --</option>';
        const adjEmpOptions = '<option value="">-- اختر الموظف --</option>' +
          this.storeEmployees.map(u => `<option value="${this.escapeHtml(u.selectionKey)}">${buildLabel(u)}</option>`).join('');
        const issueSel = document.getElementById('store-issue-emp-select');
        const adjSel = document.getElementById('store-adj-resp-select');
        const filterEmpSel = document.getElementById('store-issue-filter-emp');
        const ebEmpSel = document.getElementById('store-emp-borrow-filter');
        if (issueSel) issueSel.innerHTML = empOptions;
        if (adjSel) adjSel.innerHTML = adjEmpOptions;
        const filterOpts = '<option value="">-- كل الموظفين --</option>' +
          this.storeEmployees.map(u => `<option value="${this.escapeHtml(u.selectionKey)}">${this.escapeHtml(u.fullName)}</option>`).join('');
        if (filterEmpSel) filterEmpSel.innerHTML = filterOpts;
        if (ebEmpSel) ebEmpSel.innerHTML = filterOpts;

        // Refresh searchable dropdown list with freshly fetched employees
        this._renderStoreEmpDropdown(document.getElementById('store-issue-emp-search')?.value || '');
      }
    } catch (e) {
      console.error('Failed to load store employees:', e);
    }
  };

  proto.showStoreView = async function (storeType) {
    const raw = String(storeType || 'MECHANICAL').toUpperCase();
    const normalized = raw === 'MOTORS' ? 'MOTORS' : (raw === 'ELECTRICAL' ? 'ELECTRICAL' : 'MECHANICAL');
    const isMotors = normalized === 'MOTORS';
    this.activeView = 'store';
    this.activeStoreType = normalized;

    if (this.viewHub) this.viewHub.style.display = 'none';
    if (this.viewImport) this.viewImport.style.display = 'none';
    if (this.viewExport) this.viewExport.style.display = 'none';
    if (this.viewTransfer) this.viewTransfer.style.display = 'none';
    if (this.viewItemCard) this.viewItemCard.style.display = 'none';
    if (this.viewStore) this.viewStore.style.display = 'block';

    const targetPath = isMotors ? '/storage/motors' : (normalized === 'ELECTRICAL' ? '/storage/electrical' : '/storage/mechanical');
    if (window.location.pathname !== targetPath) {
      history.pushState({ view: 'storage', subRoute: targetPath }, '', targetPath);
    }

    const titleAr = document.getElementById('store-view-title-ar');
    const titleEn = document.getElementById('store-view-title-en');
    const addBtn = document.getElementById('btn-open-store-add-item');
    const brokenCard = document.getElementById('store-stat-broken-card');
    const condTabBtn = document.getElementById('store-tab-condition-history');
    const stdWrap = document.getElementById('store-standard-inventory-wrap');
    const dualWrap = document.getElementById('store-motors-dual-wrap');
    const stockFilterSel = document.getElementById('store-inv-stock-filter');

    if (brokenCard) brokenCard.style.display = isMotors ? 'block' : 'none';
    if (condTabBtn) condTabBtn.style.display = isMotors ? 'inline-flex' : 'none';
    if (stdWrap) stdWrap.style.display = isMotors ? 'none' : 'block';
    if (dualWrap) dualWrap.style.display = isMotors ? 'block' : 'none';

    if (stockFilterSel) {
      stockFilterSel.innerHTML = isMotors
        ? `<option value="ALL">جميع المواتير (سليم + عطلان)</option>
           <option value="WORKING">المواتير السليمة فقط</option>
           <option value="BROKEN">العطلانة والصيانة فقط</option>
           <option value="AVAILABLE">متاح للاستعارة (&gt; 0)</option>
           <option value="BORROWED">مستعارة حالياً</option>
           <option value="ISSUED">مستخدمة نهائياً</option>`
        : `<option value="ALL">جميع الأصناف</option>
           <option value="AVAILABLE">متاح (&gt; 0)</option>
           <option value="BORROWED">يوجد بها كمية مستعارة</option>
           <option value="ISSUED">مستخدمة نهائياً</option>
           <option value="OUT">نفد المتاح (0)</option>`;
    }

    if (isMotors) {
      if (titleAr) titleAr.textContent = 'مخزن المواتير';
      if (titleEn) titleEn.textContent = 'MOTORS STORE INVENTORY';
      if (addBtn) {
        addBtn.style.background = '#0B3D2E';
        const sp = addBtn.querySelector('span');
        if (sp) sp.textContent = 'إضافة ماتور جديد';
      }
    } else if (normalized === 'ELECTRICAL') {
      if (titleAr) titleAr.textContent = 'المخزن الكهربائي';
      if (titleEn) titleEn.textContent = 'ELECTRICAL STORE INVENTORY';
      if (addBtn) {
        addBtn.style.background = '#D97706';
        const sp = addBtn.querySelector('span');
        if (sp) sp.textContent = 'إضافة أداة / معدة جديدة';
      }
    } else {
      if (titleAr) titleAr.textContent = 'المخزن الميكانيكي';
      if (titleEn) titleEn.textContent = 'MECHANICAL STORE INVENTORY';
      if (addBtn) {
        addBtn.style.background = '#0284C7';
        const sp = addBtn.querySelector('span');
        if (sp) sp.textContent = 'إضافة أداة / معدة جديدة';
      }
    }

    // Reset filters cleanly on store change
    const invSearch = document.getElementById('store-inv-search');
    const invFilter = document.getElementById('store-inv-stock-filter');
    if (invSearch) invSearch.value = '';
    if (invFilter) invFilter.value = 'ALL';

    await Promise.all([
      this.loadStorePermissions(),
      this.loadStoreEmployees()
    ]);

    this.switchStoreTab('inventory');
  };

  proto.switchStoreTab = function (tabName) {
    this.activeStoreTab = tabName;
    document.querySelectorAll('.storage-store-tab-btn').forEach(b => {
      b.classList.toggle('active', b.getAttribute('data-store-tab') === tabName);
    });
    const invPanel = document.getElementById('store-panel-inventory');
    const issPanel = document.getElementById('store-panel-issues');
    const ebPanel = document.getElementById('store-panel-employee-borrows');
    const adjPanel = document.getElementById('store-panel-adjustments');
    const condPanel = document.getElementById('store-panel-condition-history');
    if (invPanel) invPanel.style.display = tabName === 'inventory' ? 'block' : 'none';
    if (issPanel) issPanel.style.display = tabName === 'issues' ? 'block' : 'none';
    if (ebPanel) ebPanel.style.display = tabName === 'employee-borrows' ? 'block' : 'none';
    if (adjPanel) adjPanel.style.display = tabName === 'adjustments' ? 'block' : 'none';
    if (condPanel) condPanel.style.display = tabName === 'condition-history' ? 'block' : 'none';

    if (tabName === 'inventory') this.loadStoreInventory();
    else if (tabName === 'issues') this.loadStoreIssues();
    else if (tabName === 'employee-borrows') this.loadEmployeeBorrows();
    else if (tabName === 'adjustments') this.loadStoreAdjustments();
    else if (tabName === 'condition-history') this.loadStoreConditionHistory();
  };

  function conditionBadgeHtml(status, statusAr) {
    const s = String(status || 'WORKING').toUpperCase();
    const cls = s === 'BROKEN' ? 'is-broken' : (s === 'MAINTENANCE' ? 'is-maintenance' : 'is-working');
    const label = statusAr || (s === 'BROKEN' ? 'عطلان' : (s === 'MAINTENANCE' ? 'صيانة' : 'سليم'));
    return `<span class="motors-cond-badge ${cls}">${label}</span>`;
  }

  proto.loadStoreInventory = async function () {
    const isMotors = this.activeStoreType === 'MOTORS';
    const tbody = document.getElementById('store-inventory-tbody');
    const wBody = document.getElementById('motors-working-tbody');
    const bBody = document.getElementById('motors-broken-tbody');
    if (!isMotors && !tbody) return;
    if (isMotors && (!wBody || !bBody)) return;
    if (!this._storePermissionsLoaded) {
      await this.loadStorePermissions();
    }
    if (isMotors) {
      wBody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#64748B;">جاري تحميل المواتير السليمة...</td></tr>';
      bBody.innerHTML = '<tr><td colspan="6" style="text-align:center;padding:2rem;color:#64748B;">جاري تحميل المواتير العطلانة والصيانة...</td></tr>';
    } else {
      tbody.innerHTML = '<tr><td colspan="6" style="text-align:center;padding:2rem;color:#64748B;">جاري تحميل بيانات المخزن...</td></tr>';
    }

    const search = document.getElementById('store-inv-search')?.value?.trim() || '';
    const stockFilter = document.getElementById('store-inv-stock-filter')?.value || 'ALL';

    try {
      const res = await ChatApi.getWarehouseStoreItems(this.activeStoreType, { search, stockFilter });
      if (!res || !res.success || !Array.isArray(res.data)) {
        const errMsg = this.escapeHtml(res?.message || 'تعذر تحميل بيانات المخزن');
        if (isMotors) {
          wBody.innerHTML = `<tr><td colspan="7" style="text-align:center;padding:2rem;color:#DC2626;">${errMsg}</td></tr>`;
          bBody.innerHTML = `<tr><td colspan="6" style="text-align:center;padding:2rem;color:#DC2626;">${errMsg}</td></tr>`;
        } else {
          tbody.innerHTML = `<tr><td colspan="6" style="text-align:center;padding:2rem;color:#DC2626;">${errMsg}</td></tr>`;
        }
        return;
      }

      this.storeItems = res.data;

      const itemFilterSel = document.getElementById('store-issue-filter-item');
      const condFilterSel = document.getElementById('store-cond-filter-item');
      if ((!search && stockFilter === 'ALL')) {
        if (itemFilterSel) {
          itemFilterSel.innerHTML = '<option value="">-- كل الأصناف --</option>' +
            this.storeItems.map(i => `<option value="${i.id}">${this.escapeHtml(i.itemName)}</option>`).join('');
        }
        if (condFilterSel) {
          condFilterSel.innerHTML = '<option value="">-- كل المواتير --</option>' +
            this.storeItems.map(i => `<option value="${i.id}">${this.escapeHtml(i.itemName)}</option>`).join('');
        }
      }

      if (isMotors) {
        const workingItems = this.storeItems.filter(x => String(x.conditionStatus || 'WORKING').toUpperCase() === 'WORKING');
        const brokenItems = this.storeItems.filter(x => String(x.conditionStatus || 'WORKING').toUpperCase() !== 'WORKING');

        const sumWorkingTotal = workingItems.reduce((acc, x) => acc + Number(x.totalQuantity || 0), 0);
        const sumAvail = workingItems.reduce((acc, x) => acc + Number(x.availableQuantity || 0), 0);
        const sumBorrowed = workingItems.reduce((acc, x) => acc + Number(x.borrowedQuantity || 0), 0);
        const sumIssued = workingItems.reduce((acc, x) => acc + Number(x.issuedQuantity || 0), 0);
        const sumBroken = brokenItems.reduce((acc, x) => acc + Number(x.totalQuantity || 0), 0);

        const setT = (id, v) => { const el = document.getElementById(id); if (el) el.textContent = v; };
        setT('store-stat-items', String(workingItems.length + brokenItems.length));
        setT('store-stat-total-qty', fmtQty(sumWorkingTotal));
        setT('store-stat-available-qty', fmtQty(sumAvail));
        setT('store-stat-borrowed-qty', fmtQty(sumBorrowed));
        setT('store-stat-issued-qty', fmtQty(sumIssued));
        setT('store-stat-broken-qty', fmtQty(sumBroken));
        setT('motors-working-count-pill', `${workingItems.length} صنف • ${fmtQty(sumWorkingTotal)} وحدة سليمة`);
        setT('motors-broken-count-pill', `${brokenItems.length} صنف • ${fmtQty(sumBroken)} وحدة خارج الخدمة`);

        // Render Section 1: Working Motors
        if (workingItems.length === 0) {
          wBody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:1.75rem;color:#64748B;">لا توجد مواتير سليمة مطابقة للبحث.</td></tr>';
        } else {
          wBody.innerHTML = workingItems.map(item => {
            const avail = Number(item.availableQuantity || 0);
            const unitTxt = this.escapeHtml(item.unit || 'ماتور');
            const availColor = avail <= 0 ? '#DC2626' : '#059669';
            const availBadgeClass = avail <= 0 ? 'badge-red' : 'badge-green';
            const subDetails = [item.description, item.notes].filter(Boolean).map(t => this.escapeHtml(t)).join(' • ');

            let actionsHtml = '<span style="font-size:0.78rem;color:#94A3B8;">عرض فقط</span>';
            if (this.canManageStores) {
              const issueDisabled = avail <= 0
                ? 'disabled title="لا توجد كمية متاحة حالياً" style="opacity:0.45;cursor:not-allowed;background:#059669;padding:5px 10px;font-size:0.76rem;white-space:nowrap;"'
                : 'title="استعارة / استخدام الماتور" style="background:#059669;padding:5px 10px;font-size:0.76rem;white-space:nowrap;"';
              actionsHtml = `
                <div style="display:flex;gap:5px;flex-wrap:wrap;align-items:center;">
                  <button type="button" class="storage-btn-primary" data-store-action="issue" data-item-id="${item.id}" ${issueDisabled}>استعارة / استخدام المعدة</button>
                  <button type="button" class="storage-btn-ghost" data-store-action="condition" data-item-id="${item.id}" style="padding:5px 9px;font-size:0.74rem;border-color:#DC2626;color:#991B1B;white-space:nowrap;">تحديث الحالة</button>
                  <button type="button" class="storage-btn-ghost" data-store-action="edit" data-item-id="${item.id}" style="padding:5px 9px;font-size:0.74rem;white-space:nowrap;">تعديل</button>
                  <button type="button" class="storage-btn-ghost" data-store-action="adjust" data-item-id="${item.id}" style="padding:5px 9px;font-size:0.74rem;border-color:#F59E0B;color:#B45309;white-space:nowrap;">تسوية</button>
                </div>`;
            }

            return `
              <tr>
                <td class="store-col-name" data-label="اسم الماتور">
                  <strong>${this.escapeHtml(item.itemName)}</strong>
                  <span class="storage-badge" style="background:#F1F5F9;color:#475569;font-size:0.7rem;margin-right:6px;">${unitTxt}</span>
                  ${subDetails ? `<div style="font-size:0.74rem;color:#64748B;margin-top:2px;">${subDetails}</div>` : ''}
                </td>
                <td data-label="إجمالي الكمية" style="font-weight:800;color:#1E40AF;">${fmtQty(item.totalQuantity)} ${unitTxt}</td>
                <td data-label="المتاح"><span class="storage-badge ${availBadgeClass}" style="font-weight:800;color:${availColor};">${fmtQty(avail)} ${unitTxt}</span></td>
                <td data-label="المستعار" style="font-weight:800;color:#7C3AED;">${fmtQty(item.borrowedQuantity)} ${unitTxt}</td>
                <td data-label="المستخدم نهائياً" style="font-weight:700;color:#D97706;">${fmtQty(item.issuedQuantity)} ${unitTxt}</td>
                <td data-label="الحالة">${conditionBadgeHtml(item.conditionStatus, this.escapeHtml(item.conditionStatusAr))}</td>
                <td class="store-col-actions" data-label="الإجراءات">${actionsHtml}</td>
              </tr>`;
          }).join('');
        }

        // Render Section 2: Broken & Maintenance Motors (NO Borrow/Use button!)
        if (brokenItems.length === 0) {
          bBody.innerHTML = '<tr><td colspan="6" style="text-align:center;padding:1.75rem;color:#64748B;">لا توجد مواتير عطلانة أو تحت الصيانة مطابقة للبحث.</td></tr>';
        } else {
          bBody.innerHTML = brokenItems.map(item => {
            const unitTxt = this.escapeHtml(item.unit || 'ماتور');
            const updatedTxt = item.conditionUpdatedAt
              ? `${this.formatDateTime(item.conditionUpdatedAt)}<div style="font-size:0.72rem;color:#64748B;">${this.escapeHtml(item.conditionUpdatedBy || '')}</div>`
              : '—';

            let actionsHtml = `<button type="button" class="storage-btn-ghost" data-store-action="cond-history" data-item-id="${item.id}" style="padding:5px 9px;font-size:0.74rem;white-space:nowrap;">السجل</button>`;
            if (this.canManageStores) {
              actionsHtml = `
                <div style="display:flex;gap:5px;flex-wrap:wrap;align-items:center;">
                  <button type="button" class="storage-btn-primary" data-store-action="condition" data-item-id="${item.id}" style="background:#0B3D2E;padding:5px 10px;font-size:0.75rem;white-space:nowrap;">تحديث الحالة / إصلاح</button>
                  <button type="button" class="storage-btn-ghost" data-store-action="edit" data-item-id="${item.id}" style="padding:5px 9px;font-size:0.74rem;white-space:nowrap;">تعديل</button>
                  <button type="button" class="storage-btn-ghost" data-store-action="cond-history" data-item-id="${item.id}" style="padding:5px 9px;font-size:0.74rem;white-space:nowrap;">السجل</button>
                </div>`;
            }

            return `
              <tr style="background:#FFFBFB;">
                <td class="store-col-name" data-label="اسم الماتور">
                  <strong>${this.escapeHtml(item.itemName)}</strong>
                  <span class="storage-badge" style="background:#FEE2E2;color:#991B1B;font-size:0.7rem;margin-right:6px;">${unitTxt}</span>
                  ${item.description ? `<div style="font-size:0.74rem;color:#64748B;margin-top:2px;">${this.escapeHtml(item.description)}</div>` : ''}
                </td>
                <td data-label="الكمية" style="font-weight:800;color:#991B1B;">${fmtQty(item.totalQuantity)} ${unitTxt}</td>
                <td data-label="الحالة وتفاصيل العطل">
                  ${conditionBadgeHtml(item.conditionStatus, this.escapeHtml(item.conditionStatusAr))}
                  ${item.conditionDetails ? `<div style="font-size:0.75rem;color:#7F1D1D;margin-top:3px;font-weight:700;">${this.escapeHtml(item.conditionDetails)}</div>` : ''}
                </td>
                <td data-label="ملاحظات" style="font-size:0.8rem;color:#475569;">${this.escapeHtml(item.notes || '—')}</td>
                <td data-label="آخر تحديث للحالة" style="font-size:0.78rem;white-space:nowrap;">${updatedTxt}</td>
                <td class="store-col-actions" data-label="الإجراءات">${actionsHtml}</td>
              </tr>`;
          }).join('');
        }
        return;
      }

      const itemsCount = this.storeItems.length;
      const sumTotal = this.storeItems.reduce((acc, x) => acc + Number(x.totalQuantity || 0), 0);
      const sumAvail = this.storeItems.reduce((acc, x) => acc + Number(x.availableQuantity || 0), 0);
      const sumBorrowed = this.storeItems.reduce((acc, x) => acc + Number(x.borrowedQuantity || 0), 0);
      const sumIssued = this.storeItems.reduce((acc, x) => acc + Number(x.issuedQuantity || 0), 0);

      const elItems = document.getElementById('store-stat-items');
      const elTotal = document.getElementById('store-stat-total-qty');
      const elAvail = document.getElementById('store-stat-available-qty');
      const elBorrowed = document.getElementById('store-stat-borrowed-qty');
      const elIssued = document.getElementById('store-stat-issued-qty');
      if (elItems) elItems.textContent = String(itemsCount);
      if (elTotal) elTotal.textContent = fmtQty(sumTotal);
      if (elAvail) elAvail.textContent = fmtQty(sumAvail);
      if (elBorrowed) elBorrowed.textContent = fmtQty(sumBorrowed);
      if (elIssued) elIssued.textContent = fmtQty(sumIssued);

      if (this.storeItems.length === 0) {
        tbody.innerHTML = '<tr><td colspan="6" style="text-align:center;padding:2rem;color:#64748B;">لا توجد أصناف مطابقة للبحث في هذا المخزن.</td></tr>';
        return;
      }

      tbody.innerHTML = this.storeItems.map(item => {
        const avail = Number(item.availableQuantity || 0);
        const borrowed = Number(item.borrowedQuantity || 0);
        const issued = Number(item.issuedQuantity || 0);
        const unitTxt = this.escapeHtml(item.unit || 'قطعة');
        const availColor = avail <= 0 ? '#DC2626' : '#059669';
        const availBadgeClass = avail <= 0 ? 'badge-red' : 'badge-green';

        let actionsHtml = '<span style="font-size:0.78rem;color:#94A3B8;">عرض فقط</span>';
        if (this.canManageStores) {
          const issueDisabled = avail <= 0
            ? 'disabled title="لا توجد كمية متاحة حالياً" style="opacity:0.45;cursor:not-allowed;background:#059669;padding:6px 12px;font-size:0.78rem;display:inline-flex;align-items:center;gap:4px;white-space:nowrap;"'
            : 'title="استعارة / استخدام المعدة" style="background:#059669;padding:6px 12px;font-size:0.78rem;display:inline-flex;align-items:center;gap:4px;white-space:nowrap;"';
          actionsHtml = `
            <div style="display:flex;gap:6px;flex-wrap:wrap;align-items:center;">
              <button type="button" class="storage-btn-primary" data-store-action="issue" data-item-id="${item.id}" ${issueDisabled}>استعارة / استخدام المعدة</button>
              <button type="button" class="storage-btn-ghost" data-store-action="adjust" data-item-id="${item.id}" style="padding:5px 10px;font-size:0.76rem;border-color:#F59E0B;color:#B45309;white-space:nowrap;">تسوية المخزون</button>
            </div>`;
        }

        const subDetails = [item.description, item.notes].filter(Boolean).map(t => this.escapeHtml(t)).join(' • ');

        return `
          <tr>
            <td class="store-col-name" data-label="اسم المعدة">
              <strong>${this.escapeHtml(item.itemName)}</strong>
              <span class="storage-badge" style="background:#F1F5F9;color:#475569;font-size:0.7rem;margin-right:6px;">${unitTxt}</span>
              ${subDetails ? `<div style="font-size:0.74rem;color:#64748B;margin-top:2px;">${subDetails}</div>` : ''}
            </td>
            <td data-label="إجمالي الكمية" style="font-weight:800;color:#1E40AF;">${fmtQty(item.totalQuantity)} ${unitTxt}</td>
            <td data-label="الكمية المتاحة"><span class="storage-badge ${availBadgeClass}" style="font-weight:800;color:${availColor};">${fmtQty(avail)} ${unitTxt}</span></td>
            <td data-label="الكمية المستعارة" style="font-weight:800;color:#7C3AED;">${fmtQty(borrowed)} ${unitTxt}</td>
            <td data-label="الكمية المستخدمة نهائياً" style="font-weight:700;color:#D97706;">${fmtQty(issued)} ${unitTxt}</td>
            <td class="store-col-actions" data-label="الإجراءات">${actionsHtml}</td>
          </tr>
        `;
      }).join('');
    } catch (err) {
      console.error('Store inventory load error:', err);
      if (isMotors) {
        wBody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#DC2626;">حدث خطأ أثناء تحميل المواتير.</td></tr>';
        bBody.innerHTML = '<tr><td colspan="6" style="text-align:center;padding:2rem;color:#DC2626;">حدث خطأ أثناء تحميل المواتير.</td></tr>';
      } else {
        tbody.innerHTML = '<tr><td colspan="6" style="text-align:center;padding:2rem;color:#DC2626;">حدث خطأ أثناء تحميل بيانات المخزن.</td></tr>';
      }
    }
  };

  proto.loadStoreIssues = async function () {
    const tbody = document.getElementById('store-issues-tbody');
    if (!tbody) return;
    tbody.innerHTML = '<tr><td colspan="8" style="text-align:center;padding:2rem;color:#64748B;">جاري تحميل سجل الصرف والاستعارة...</td></tr>';

    const empFilterParsed = parseEmployeeSelectionKey(document.getElementById('store-issue-filter-emp')?.value || '');
    const params = {
      search: document.getElementById('store-issue-filter-search')?.value?.trim() || '',
      issueType: document.getElementById('store-issue-filter-type')?.value || 'ALL',
      status: document.getElementById('store-issue-filter-status')?.value || 'ALL',
      itemId: document.getElementById('store-issue-filter-item')?.value || '',
      storeEmployeeId: empFilterParsed.storeEmployeeId || '',
      employeeId: empFilterParsed.userId || '',
      fromDate: document.getElementById('store-issue-filter-from')?.value || '',
      toDate: document.getElementById('store-issue-filter-to')?.value || ''
    };

    try {
      const res = await ChatApi.getWarehouseStoreIssues(this.activeStoreType, params);
      if (!res || !res.success || !Array.isArray(res.data)) {
        tbody.innerHTML = `<tr><td colspan="8" style="text-align:center;padding:2rem;color:#DC2626;">${this.escapeHtml(res?.message || 'تعذر تحميل السجل')}</td></tr>`;
        return;
      }

      this.storeIssues = res.data;
      if (this.storeIssues.length === 0) {
        tbody.innerHTML = '<tr><td colspan="8" style="text-align:center;padding:2rem;color:#64748B;">لا توجد حركات صرف أو استعارة مسجلة في هذا المخزن.</td></tr>';
        return;
      }

      tbody.innerHTML = this.storeIssues.map(r => {
        const expectedStr = r.expectedReturnDate ? String(r.expectedReturnDate).slice(0, 10) : '';
        const actualStr = r.actualReturnAt ? this.formatDateTime(r.actualReturnAt) : '';
        let returnColHtml = '<span style="color:#94A3B8;">—</span>';
        if (r.issueType === 'BORROW') {
          const expHtml = expectedStr
            ? `<div style="${r.isOverdue ? 'color:#DC2626;font-weight:800;' : ''}">المتوقع: ${this.escapeHtml(expectedStr)}</div>`
            : '<div style="color:#64748B;font-size:0.76rem;">الإرجاع المتوقع: غير محدد</div>';
          const actHtml = actualStr
            ? `<div style="font-size:0.74rem;color:#15803D;margin-top:2px;">الإرجاع الفعلي: ${this.escapeHtml(actualStr)}</div>`
            : '';
          const retNotesHtml = r.returnNotes
            ? `<div style="font-size:0.73rem;color:#475569;margin-top:2px;">ملاحظات الإرجاع: ${this.escapeHtml(r.returnNotes)}</div>`
            : '';
          returnColHtml = expHtml + actHtml + retNotesHtml;
        }
        const remHtml = (r.issueType === 'BORROW' && Number(r.returnedQuantity || 0) > 0 && Number(r.remainingBorrowedQuantity || 0) > 0)
          ? `<div style="font-size:0.72rem;color:#6D28D9;">مُرجع: ${fmtQty(r.returnedQuantity)} / متبقي: ${fmtQty(r.remainingBorrowedQuantity)}</div>`
          : '';
        const returnBtnHtml = (this.canManageStores && r.canReturn)
          ? `<div style="margin-top:5px;"><button type="button" class="storage-btn-primary" data-return-issue-id="${r.id}" style="background:#7C3AED;border-color:#6D28D9;padding:4px 9px;font-size:0.73rem;">تسجيل إرجاع المعدة</button></div>`
          : '';
        const detailSub = [r.purpose, r.notes].filter(Boolean).map(t => this.escapeHtml(t)).join(' • ');

        return `
          <tr>
            <td><strong>${this.escapeHtml(r.employeeName)}</strong>${r.employeeDepartment ? `<div style="font-size:0.74rem;color:#64748B;">${this.escapeHtml(r.employeeDepartment)}</div>` : ''}</td>
            <td><strong>${this.escapeHtml(r.itemName)}</strong>${detailSub ? `<div style="font-size:0.74rem;color:#64748B;">${detailSub}</div>` : ''}</td>
            <td style="font-weight:800;">${fmtQty(r.quantityIssued)} ${this.escapeHtml(r.unit)}${remHtml}</td>
            <td>${this.escapeHtml(r.issueTypeAr)}</td>
            <td style="white-space:nowrap;">${fmtDateOnly(r.issuedAt)}</td>
            <td style="white-space:nowrap;">${fmtTimeOnly(r.issuedAt)}</td>
            <td>${returnColHtml}</td>
            <td>${statusBadgeHtml(r.status, this.escapeHtml(r.statusAr))}${returnBtnHtml}</td>
          </tr>
        `;
      }).join('');
    } catch (err) {
      console.error('Store issues load error:', err);
      tbody.innerHTML = '<tr><td colspan="8" style="text-align:center;padding:2rem;color:#DC2626;">تعذر تحميل السجل.</td></tr>';
    }
  };

  proto.loadEmployeeBorrows = async function () {
    const tbody = document.getElementById('store-emp-borrows-tbody');
    if (!tbody) return;
    tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#64748B;">جاري تحميل عهدة واستعارات الموظفين...</td></tr>';

    const ebFilterParsed = parseEmployeeSelectionKey(document.getElementById('store-emp-borrow-filter')?.value || '');
    const params = {
      storeEmployeeId: ebFilterParsed.storeEmployeeId || '',
      employeeId: ebFilterParsed.userId || '',
      search: document.getElementById('store-emp-borrow-search')?.value?.trim() || ''
    };

    try {
      const res = await ChatApi.getWarehouseStoreEmployeeBorrows(this.activeStoreType, params);
      if (!res || !res.success || !Array.isArray(res.data)) {
        tbody.innerHTML = `<tr><td colspan="7" style="text-align:center;padding:2rem;color:#DC2626;">${this.escapeHtml(res?.message || 'تعذر تحميل استعارات الموظفين')}</td></tr>`;
        return;
      }

      const list = res.data;
      this.employeeBorrowsCache = list;
      if (list.length === 0) {
        tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#64748B;">لا توجد معدات مستعارة حالياً لدى أي موظف في هذا المخزن.</td></tr>';
        return;
      }

      tbody.innerHTML = list.map(b => {
        const expectedStr = b.expectedReturnDate ? String(b.expectedReturnDate).slice(0, 10) : '—';
        const retAction = this.canManageStores
          ? `<button type="button" class="storage-btn-primary" data-return-issue-id="${b.issueRecordId}" style="background:#7C3AED;border-color:#6D28D9;padding:5px 10px;font-size:0.75rem;">تسجيل إرجاع المعدة</button>`
          : '<span style="color:#94A3B8;font-size:0.78rem;">عرض فقط</span>';
        return `
          <tr>
            <td><strong>${this.escapeHtml(b.employeeName)}</strong>${b.employeeDepartment ? `<div style="font-size:0.74rem;color:#64748B;">${this.escapeHtml(b.employeeDepartment)}</div>` : ''}</td>
            <td><strong>${this.escapeHtml(b.itemName)}</strong><div style="font-size:0.74rem;color:#64748B;">${this.escapeHtml(b.purpose)}</div></td>
            <td style="font-weight:800;color:#7C3AED;">${fmtQty(b.remainingBorrowedQuantity)} ${this.escapeHtml(b.unit)} <span style="font-size:0.72rem;color:#64748B;">(من أصل ${fmtQty(b.originalBorrowedQuantity)})</span></td>
            <td style="white-space:nowrap;">${this.formatDateTime(b.issuedAt)}</td>
            <td style="white-space:nowrap;${b.isOverdue ? 'color:#DC2626;font-weight:800;' : ''}">${this.escapeHtml(expectedStr)}</td>
            <td>${statusBadgeHtml(b.status, this.escapeHtml(b.statusAr))}</td>
            <td>${retAction}</td>
          </tr>
        `;
      }).join('');
    } catch (err) {
      console.error('Employee borrows load error:', err);
      tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#DC2626;">حدث خطأ أثناء تحميل استعارات الموظفين.</td></tr>';
    }
  };

  proto.loadStoreAdjustments = async function () {
    const tbody = document.getElementById('store-adjustments-tbody');
    if (!tbody) return;
    tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#64748B;">جاري تحميل سجل التسويات...</td></tr>';

    const params = {
      search: document.getElementById('store-adj-filter-search')?.value?.trim() || '',
      type: document.getElementById('store-adj-filter-type')?.value || 'ALL'
    };

    try {
      const res = await ChatApi.getWarehouseStoreAdjustments(this.activeStoreType, params);
      if (!res || !res.success || !Array.isArray(res.data)) {
        tbody.innerHTML = `<tr><td colspan="7" style="text-align:center;padding:2rem;color:#DC2626;">${this.escapeHtml(res?.message || 'تعذر تحميل سجل التسويات')}</td></tr>`;
        return;
      }

      this.storeAdjustments = res.data;
      if (this.storeAdjustments.length === 0) {
        tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#64748B;">لا توجد تسويات مخزنية مسجلة في هذا المخزن حتى الآن.</td></tr>';
        return;
      }

      tbody.innerHTML = this.storeAdjustments.map(a => {
        const sign = Number(a.quantityDelta) >= 0 ? '+' : '';
        const deltaColor = Number(a.quantityDelta) >= 0 ? '#059669' : '#DC2626';
        return `
          <tr>
            <td style="white-space:nowrap;">${this.formatDateTime(a.adjustmentAt)}</td>
            <td><strong>${this.escapeHtml(a.itemName)}</strong></td>
            <td><span class="storage-badge badge-orange">${this.escapeHtml(a.adjustmentTypeAr || a.adjustmentType)}</span></td>
            <td style="font-weight:800;color:${deltaColor};">${sign}${fmtQty(a.quantityDelta)} ${this.escapeHtml(a.unit)}</td>
            <td>${fmtQty(a.previousTotalQuantity)} ← <strong>${fmtQty(a.newTotalQuantity)}</strong></td>
            <td>${this.escapeHtml(a.reason)}</td>
            <td>${this.escapeHtml(a.responsibleEmployeeName)}</td>
          </tr>
        `;
      }).join('');
    } catch (err) {
      console.error('Store adjustments load error:', err);
      tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#DC2626;">تعذر تحميل سجل التسويات.</td></tr>';
    }
  };

  proto.openStoreAddItemModal = function () {
    this.isAddingStoreItem = false;
    this.currentStoreAddRequestId = newReqId();
    const isMotors = this.activeStoreType === 'MOTORS';
    const label = document.getElementById('store-add-modal-store-label');
    if (label) {
      label.textContent = isMotors
        ? 'سيتم الحفظ في: مخزن المواتير'
        : (this.activeStoreType === 'ELECTRICAL' ? 'سيتم الحفظ في: المخزن الكهربائي' : 'سيتم الحفظ في: المخزن الميكانيكي');
    }
    const condWrap = document.getElementById('store-add-condition-wrap');
    if (condWrap) condWrap.style.display = isMotors ? 'grid' : 'none';
    document.getElementById('store-add-item-form')?.reset();
    const unitEl = document.getElementById('store-add-unit');
    if (unitEl) unitEl.value = isMotors ? 'ماتور' : 'قطعة';
    const condEl = document.getElementById('store-add-condition');
    if (condEl) condEl.value = 'WORKING';
    ['err-store-add-name', 'err-store-add-qty', 'err-store-add-unit'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.textContent = '';
    });
    const btn = document.getElementById('btn-save-store-add-item');
    if (btn) { btn.disabled = false; btn.textContent = 'حفظ الصنف'; }
    const m = document.getElementById('storage-store-add-item-modal');
    if (m) m.style.display = 'flex';
  };

  proto.submitStoreAddItem = async function () {
    if (this.isAddingStoreItem) return;
    const isMotors = this.activeStoreType === 'MOTORS';
    const name = document.getElementById('store-add-name')?.value?.trim() || '';
    const desc = document.getElementById('store-add-desc')?.value?.trim() || '';
    const qtyRaw = document.getElementById('store-add-qty')?.value ?? '';
    const unit = document.getElementById('store-add-unit')?.value?.trim() || '';
    const notes = document.getElementById('store-add-notes')?.value?.trim() || '';
    const conditionStatus = isMotors ? (document.getElementById('store-add-condition')?.value || 'WORKING') : 'WORKING';
    const conditionDetails = isMotors ? (document.getElementById('store-add-condition-details')?.value?.trim() || null) : null;

    const eName = document.getElementById('err-store-add-name');
    const eQty = document.getElementById('err-store-add-qty');
    const eUnit = document.getElementById('err-store-add-unit');
    if (eName) eName.textContent = '';
    if (eQty) eQty.textContent = '';
    if (eUnit) eUnit.textContent = '';

    let valid = true;
    if (!name) { if (eName) eName.textContent = 'اسم الصنف مطلوب.'; valid = false; }
    const qty = Number(qtyRaw);
    if (qtyRaw === '' || !Number.isFinite(qty) || qty < 0) { if (eQty) eQty.textContent = 'الكمية غير صالحة.'; valid = false; }
    if (!unit) { if (eUnit) eUnit.textContent = 'وحدة القياس مطلوبة.'; valid = false; }
    if (!valid) return;

    this.isAddingStoreItem = true;
    const btn = document.getElementById('btn-save-store-add-item');
    if (btn) { btn.disabled = true; btn.textContent = 'جاري الحفظ...'; }

    try {
      const res = await ChatApi.createWarehouseStoreItem({
        storeType: this.activeStoreType,
        itemName: name,
        description: desc || null,
        initialQuantity: qty,
        unit,
        notes: notes || null,
        conditionStatus,
        conditionDetails,
        clientRequestId: this.currentStoreAddRequestId
      });
      if (!res || !res.success) {
        this.showToast?.(res?.message || 'تعذر حفظ الصنف.', true);
        return;
      }
      this.closeStoreModal('storage-store-add-item-modal');
      this.showToast?.(res.message || 'تم إضافة الصنف بنجاح');
      await this.loadStoreInventory();
      this.loadStoreHubBadges();
    } catch (ex) {
      this.showToast?.(ex.message || 'حدث خطأ أثناء الحفظ.', true);
    } finally {
      this.isAddingStoreItem = false;
      if (btn) { btn.disabled = false; btn.textContent = 'حفظ الصنف'; }
    }
  };

  proto.openStoreEditModal = function (itemId) {
    const item = (this.storeItems || []).find(i => i.id === itemId);
    if (!item) return;
    document.getElementById('store-edit-item-id').value = String(item.id);
    document.getElementById('store-edit-modal-subtitle').textContent = item.itemName;
    document.getElementById('store-edit-name').value = item.itemName || '';
    document.getElementById('store-edit-desc').value = item.description || '';
    document.getElementById('store-edit-unit').value = item.unit || 'ماتور';
    document.getElementById('store-edit-notes').value = item.notes || '';
    document.getElementById('err-store-edit-name').textContent = '';
    document.getElementById('err-store-edit-unit').textContent = '';
    const m = document.getElementById('storage-store-edit-modal');
    if (m) m.style.display = 'flex';
  };

  proto.submitStoreEditItem = async function () {
    const id = Number(document.getElementById('store-edit-item-id')?.value);
    const name = document.getElementById('store-edit-name')?.value?.trim() || '';
    const desc = document.getElementById('store-edit-desc')?.value?.trim() || '';
    const unit = document.getElementById('store-edit-unit')?.value?.trim() || '';
    const notes = document.getElementById('store-edit-notes')?.value?.trim() || '';
    const eName = document.getElementById('err-store-edit-name');
    const eUnit = document.getElementById('err-store-edit-unit');
    if (eName) eName.textContent = '';
    if (eUnit) eUnit.textContent = '';
    if (!name) { if (eName) eName.textContent = 'الاسم مطلوب.'; return; }
    if (!unit) { if (eUnit) eUnit.textContent = 'وحدة القياس مطلوبة.'; return; }

    const btn = document.getElementById('btn-save-store-edit');
    if (btn) { btn.disabled = true; btn.textContent = 'جاري الحفظ...'; }
    try {
      const res = await ChatApi.updateWarehouseStoreItem(id, { itemName: name, description: desc || null, unit, notes: notes || null });
      if (!res || !res.success) {
        this.showToast?.(res?.message || 'تعذر تحديث البيانات.', true);
        return;
      }
      this.closeStoreModal('storage-store-edit-modal');
      this.showToast?.(res.message || 'تم تحديث البيانات بنجاح');
      await this.loadStoreInventory();
      this.loadStoreHubBadges();
    } catch (ex) {
      this.showToast?.(ex.message || 'حدث خطأ أثناء التحديث.', true);
    } finally {
      if (btn) { btn.disabled = false; btn.textContent = 'حفظ التعديلات'; }
    }
  };

  proto.openStoreConditionModal = function (itemId) {
    const item = (this.storeItems || []).find(i => i.id === itemId);
    if (!item) return;
    this.currentStoreCondRequestId = newReqId();
    document.getElementById('store-cond-item-id').value = String(item.id);
    document.getElementById('store-cond-item-title').textContent = item.itemName;
    const banner = document.getElementById('store-cond-current-banner');
    if (banner) {
      banner.innerHTML = `الحالة الحالية: ${conditionBadgeHtml(item.conditionStatus, this.escapeHtml(item.conditionStatusAr))} ${item.conditionDetails ? `— ${this.escapeHtml(item.conditionDetails)}` : ''}`;
    }
    document.getElementById('store-cond-status').value = item.conditionStatus || 'WORKING';
    document.getElementById('store-cond-details').value = item.conditionDetails || '';
    document.getElementById('store-cond-notes').value = '';
    const errEl = document.getElementById('err-store-cond-form');
    if (errEl) errEl.textContent = '';
    const m = document.getElementById('storage-store-condition-modal');
    if (m) m.style.display = 'flex';
  };

  proto.submitStoreConditionUpdate = async function () {
    const id = Number(document.getElementById('store-cond-item-id')?.value);
    const status = document.getElementById('store-cond-status')?.value || 'WORKING';
    const details = document.getElementById('store-cond-details')?.value?.trim() || '';
    const notes = document.getElementById('store-cond-notes')?.value?.trim() || '';
    const errEl = document.getElementById('err-store-cond-form');
    if (errEl) errEl.textContent = '';

    const btn = document.getElementById('btn-save-store-cond');
    if (btn) { btn.disabled = true; btn.textContent = 'جاري الحفظ...'; }
    try {
      const res = await ChatApi.updateWarehouseStoreItemCondition(id, {
        conditionStatus: status,
        conditionDetails: details || null,
        notes: notes || null,
        clientRequestId: this.currentStoreCondRequestId
      });
      if (!res || !res.success) {
        if (errEl) errEl.textContent = res?.message || 'تعذر تحديث الحالة.';
        this.showToast?.(res?.message || 'تعذر تحديث الحالة.', true);
        return;
      }
      this.closeStoreModal('storage-store-condition-modal');
      this.showToast?.(res.message || 'تم تحديث حالة الماتور بنجاح');
      await this.loadStoreInventory();
      this.loadStoreHubBadges();
    } catch (ex) {
      if (errEl) errEl.textContent = ex.message || 'حدث خطأ أثناء تحديث الحالة.';
      this.showToast?.(ex.message || 'حدث خطأ أثناء تحديث الحالة.', true);
    } finally {
      if (btn) { btn.disabled = false; btn.textContent = 'حفظ الحالة الجديدة'; }
    }
  };

  proto.loadStoreConditionHistory = async function () {
    const tbody = document.getElementById('store-condition-history-tbody');
    if (!tbody) return;
    tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#64748B;">جاري تحميل سجل تغيير حالة المواتير...</td></tr>';

    const params = {
      search: document.getElementById('store-cond-filter-search')?.value?.trim() || '',
      itemId: document.getElementById('store-cond-filter-item')?.value || ''
    };
    try {
      const res = await ChatApi.getWarehouseStoreConditionHistory(this.activeStoreType, params);
      if (!res || !res.success || !Array.isArray(res.data)) {
        tbody.innerHTML = `<tr><td colspan="7" style="text-align:center;padding:2rem;color:#DC2626;">${this.escapeHtml(res?.message || 'تعذر تحميل السجل')}</td></tr>`;
        return;
      }
      if (res.data.length === 0) {
        tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#64748B;">لا توجد سجلات لتغيير حالة المواتير مطابقة للبحث.</td></tr>';
        return;
      }
      tbody.innerHTML = res.data.map(h => `
        <tr>
          <td style="white-space:nowrap;">${this.formatDateTime(h.changedAt)}</td>
          <td><strong>${this.escapeHtml(h.itemName)}</strong></td>
          <td>${conditionBadgeHtml(h.previousCondition, this.escapeHtml(h.previousConditionAr))}</td>
          <td>${conditionBadgeHtml(h.newCondition, this.escapeHtml(h.newConditionAr))}</td>
          <td>${this.escapeHtml(h.conditionDetails || '—')}</td>
          <td>${this.escapeHtml(h.notes || '—')}</td>
          <td><strong>${this.escapeHtml(h.changedBy)}</strong></td>
        </tr>
      `).join('');
    } catch (err) {
      console.error('Condition history load error:', err);
      tbody.innerHTML = '<tr><td colspan="7" style="text-align:center;padding:2rem;color:#DC2626;">تعذر تحميل السجل.</td></tr>';
    }
  };

  proto.openStoreIssueModal = function (itemId) {
    const item = (this.storeItems || []).find(i => i.id === itemId);
    if (!item) return;

    this.isIssuingStoreItem = false;
    this.currentStoreIssueRequestId = newReqId();
    this._selectedIssueEmpKey = '';
    this._highlightedEmpIdx = -1;
    document.getElementById('store-issue-form')?.reset();
    document.getElementById('store-issue-item-id').value = String(item.id);
    const searchInput = document.getElementById('store-issue-emp-search');
    const clearBtn = document.getElementById('btn-clear-store-issue-emp');
    if (searchInput) searchInput.value = '';
    if (clearBtn) clearBtn.style.display = 'none';
    this._closeStoreEmpDropdown();
    if (!Array.isArray(this.storeEmployees) || this.storeEmployees.length === 0) {
      this.loadStoreEmployees();
    } else {
      this._renderStoreEmpDropdown('');
    }
    const typeSel = document.getElementById('store-issue-type');
    if (typeSel) typeSel.value = 'BORROW';
    this._toggleExpectedReturnVisibility();
    this._toggleManualEmployeeVisibility();

    const titleEl = document.getElementById('store-issue-item-title');
    if (titleEl) titleEl.textContent = item.itemName;
    const roEl = document.getElementById('store-issue-item-name-readonly');
    if (roEl) roEl.value = item.itemName;
    const availEl = document.getElementById('store-issue-available-display');
    if (availEl) availEl.textContent = `${fmtQty(item.availableQuantity)} ${item.unit}`;

    const now = new Date();
    const dEl = document.getElementById('store-issue-date');
    const tEl = document.getElementById('store-issue-time');
    const expEl = document.getElementById('store-issue-expected-return');
    const todayIso = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    if (dEl) dEl.value = todayIso;
    if (tEl) tEl.value = `${String(now.getHours()).padStart(2, '0')}:${String(now.getMinutes()).padStart(2, '0')}`;
    if (expEl) expEl.value = ''; // Return date is optional and can remain empty

    ['err-store-issue-emp', 'err-store-issue-emp-manual', 'err-store-issue-qty', 'err-store-issue-date', 'err-store-issue-time', 'err-store-issue-expected-return', 'err-store-issue-purpose'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.textContent = '';
    });

    const btn = document.getElementById('btn-confirm-store-issue');
    if (btn) { btn.disabled = false; btn.textContent = 'تأكيد الاستعارة / الاستخدام'; }
    const approveBtn = document.getElementById('btn-approve-store-issue');
    if (approveBtn) { approveBtn.disabled = false; approveBtn.textContent = 'اعتماد العملية'; }
    const confirmErr = document.getElementById('store-issue-confirm-error');
    if (confirmErr) { confirmErr.style.display = 'none'; confirmErr.textContent = ''; }

    this._pendingStoreIssuePayload = null;
    this._setStoreIssueStep('FORM');

    const m = document.getElementById('storage-store-issue-modal');
    if (m) {
      clearTimeout(this._storeIssueCloseTimer);
      m.style.display = 'flex';
      // Force reflow so right-side slide-in animation plays smoothly every open
      void m.offsetWidth;
      m.classList.add('open');
    }
  };

  proto.proceedStoreIssueConfirmation = function () {
    if (this.isIssuingStoreItem) return;
    if (this._storeIssueStep === 'CONFIRM') {
      this.approveStoreIssue();
      return;
    }

    const itemId = Number(document.getElementById('store-issue-item-id')?.value);
    const empKey = this._selectedIssueEmpKey || document.getElementById('store-issue-emp-select')?.value || '';
    const empParsed = parseEmployeeSelectionKey(empKey);
    const selectedEmpObj = this._findStoreEmployeeByKey(empKey);
    const empManual = document.getElementById('store-issue-emp-manual')?.value?.trim() || '';
    const qtyRaw = document.getElementById('store-issue-qty')?.value || '';
    const issueType = document.getElementById('store-issue-type')?.value || 'BORROW';
    const dateVal = document.getElementById('store-issue-date')?.value || '';
    const timeVal = document.getElementById('store-issue-time')?.value || '';
    const expReturn = document.getElementById('store-issue-expected-return')?.value || '';
    const purpose = document.getElementById('store-issue-purpose')?.value?.trim() || '';
    const notes = document.getElementById('store-issue-notes')?.value?.trim() || '';

    const setErr = (id, msg) => { const el = document.getElementById(id); if (el) el.textContent = msg; };
    ['err-store-issue-emp', 'err-store-issue-emp-manual', 'err-store-issue-qty', 'err-store-issue-date', 'err-store-issue-time', 'err-store-issue-expected-return', 'err-store-issue-purpose'].forEach(id => setErr(id, ''));

    const isManualEmp = empParsed.type === 'MANUAL';
    let ok = true;
    const qty = Number(qtyRaw);
    const item = (this.storeItems || []).find(i => i.id === itemId);
    if (!empKey || empParsed.type === 'NONE') { setErr('err-store-issue-emp', 'يرجى اختيار الموظف من القائمة أو الإدخال اليدوي.'); ok = false; }
    if (isManualEmp && !empManual) { setErr('err-store-issue-emp-manual', 'يرجى إدخال اسم الموظف.'); ok = false; }
    if (!Number.isFinite(qty) || qty <= 0) { setErr('err-store-issue-qty', 'الكمية يجب أن تكون أكبر من صفر.'); ok = false; }
    else if (item && qty > Number(item.availableQuantity || 0)) {
      setErr('err-store-issue-qty', `لا يمكن صرف أكثر من المتاح (${fmtQty(item.availableQuantity)} ${item.unit}).`);
      ok = false;
    }
    if (!dateVal) { setErr('err-store-issue-date', 'تاريخ الحركة مطلوب.'); ok = false; }
    if (!timeVal) { setErr('err-store-issue-time', 'وقت الحركة مطلوب.'); ok = false; }
    if (!ok) return;

    const unitTxt = item?.unit || 'قطعة';
    const availBefore = Number(item?.availableQuantity || 0);
    const availAfter = Math.max(0, availBefore - qty);
    const empDisplayName = isManualEmp ? empManual : (selectedEmpObj?.fullName || '');
    const empDept = isManualEmp ? '' : (selectedEmpObj?.department || '');
    const isBorrow = issueType === 'BORROW';
    const storeNameAr = this.activeStoreType === 'MOTORS'
      ? 'مخزن المواتير'
      : (this.activeStoreType === 'ELECTRICAL' ? 'المخزن الكهربائي' : 'المخزن الميكانيكي');

    // Store prepared payload in memory ONLY — nothing is sent or deducted until 'اعتماد العملية'
    this._pendingStoreIssuePayload = {
      itemId,
      body: {
        storeEmployeeId: empParsed.storeEmployeeId || null,
        employeeUserId: empParsed.type === 'USER' ? empParsed.userId : (selectedEmpObj?.userId || null),
        employeeName: isManualEmp ? empManual : null,
        quantity: qty,
        issueType,
        issuedAt: `${dateVal}T${timeVal}:00`,
        expectedReturnDate: (isBorrow && expReturn) ? expReturn : null,
        purpose: purpose || null,
        notes: notes || null,
        clientRequestId: this.currentStoreIssueRequestId
      }
    };

    const setText = (id, val) => { const el = document.getElementById(id); if (el) el.textContent = val; };
    setText('store-confirm-store-name', storeNameAr);
    setText('store-confirm-item-name', item?.itemName || '—');
    setText('store-confirm-emp-name', empDisplayName || '—');

    const deptEl = document.getElementById('store-confirm-emp-dept');
    if (deptEl) {
      deptEl.textContent = empDept;
      deptEl.style.display = empDept ? 'inline' : 'none';
    }

    const typeEl = document.getElementById('store-confirm-issue-type');
    if (typeEl) {
      typeEl.textContent = isBorrow ? 'استعارة مؤقتة' : 'استخدام دائم / لن يتم إرجاعه';
      typeEl.style.color = isBorrow ? '#6D28D9' : '#B45309';
    }

    setText('store-confirm-qty', `${fmtQty(qty)} ${unitTxt}`);
    setText('store-confirm-avail-preview', `${fmtQty(availBefore)} ← ${fmtQty(availAfter)} ${unitTxt}`);
    setText('store-confirm-datetime', `${dateVal} • ${timeVal}`);

    const expRow = document.getElementById('store-confirm-expected-return-row');
    if (expRow) expRow.style.display = isBorrow ? 'flex' : 'none';
    setText('store-confirm-expected-return', expReturn || 'غير محدد');

    const purposeRow = document.getElementById('store-confirm-purpose-row');
    if (purposeRow) purposeRow.style.display = purpose ? 'flex' : 'none';
    setText('store-confirm-purpose', purpose);

    const notesRow = document.getElementById('store-confirm-notes-row');
    if (notesRow) notesRow.style.display = notes ? 'flex' : 'none';
    setText('store-confirm-notes', notes);

    this._closeStoreEmpDropdown();
    this._setStoreIssueStep('CONFIRM');
  };

  proto.approveStoreIssue = async function () {
    if (this.isIssuingStoreItem) return;
    const pending = this._pendingStoreIssuePayload;
    if (!pending || !pending.itemId || !pending.body) {
      this._setStoreIssueStep('FORM');
      return;
    }

    this.isIssuingStoreItem = true;
    const approveBtn = document.getElementById('btn-approve-store-issue');
    const backBtn = document.getElementById('btn-back-store-issue-edit');
    const errBox = document.getElementById('store-issue-confirm-error');
    if (errBox) { errBox.style.display = 'none'; errBox.textContent = ''; }
    if (approveBtn) { approveBtn.disabled = true; approveBtn.textContent = 'جاري الاعتماد والحفظ...'; }
    if (backBtn) backBtn.disabled = true;

    try {
      const res = await ChatApi.issueWarehouseStoreItem(pending.itemId, pending.body);
      if (!res || !res.success) {
        const msg = res?.message || 'تعذر تنفيذ العملية.';
        if (errBox) { errBox.textContent = msg; errBox.style.display = 'block'; }
        this.showToast?.(msg, true);
        return;
      }
      this.closeStoreModal('storage-store-issue-modal');
      this.showToast?.(res.message || 'تم تسجيل العملية بنجاح');
      await Promise.all([
        this.loadStoreInventory(),
        this.loadStoreIssues(),
        this.loadEmployeeBorrows()
      ]);
      this.loadStoreHubBadges();
    } catch (ex) {
      const msg = ex.message || 'حدث خطأ أثناء التنفيذ.';
      if (errBox) { errBox.textContent = msg; errBox.style.display = 'block'; }
      this.showToast?.(msg, true);
    } finally {
      this.isIssuingStoreItem = false;
      if (approveBtn) { approveBtn.disabled = false; approveBtn.textContent = 'اعتماد العملية'; }
      if (backBtn) backBtn.disabled = false;
    }
  };

  proto.submitStoreIssue = async function () {
    // Kept for backward compatibility: routes into confirmation step instead of immediate save
    this.proceedStoreIssueConfirmation();
  };

  proto.openStoreReturnModal = function (issueId) {
    let rec = (this.storeIssues || []).find(x => x.id === issueId);
    let itemName = rec?.itemName;
    let empName = rec?.employeeName;
    let rem = rec?.remainingBorrowedQuantity;
    let unit = rec?.unit || 'قطعة';

    if (!rec) {
      const eb = (this.employeeBorrowsCache || []).find(x => x.issueRecordId === issueId);
      if (eb) {
        itemName = eb.itemName;
        empName = eb.employeeName;
        rem = eb.remainingBorrowedQuantity;
        unit = eb.unit || 'قطعة';
      }
    }
    if (!itemName) return;

    this.isReturningStoreItem = false;
    this.currentStoreReturnRequestId = newReqId();
    this._activeReturnMax = Number(rem || 0);
    document.getElementById('store-return-form')?.reset();
    document.getElementById('store-return-issue-id').value = String(issueId);

    const tEl = document.getElementById('store-return-item-title');
    if (tEl) tEl.textContent = itemName;
    const tDisp = document.getElementById('store-return-item-name-display');
    if (tDisp) tDisp.textContent = itemName;
    const eEl = document.getElementById('store-return-emp-name');
    if (eEl) eEl.textContent = empName;
    const rEl = document.getElementById('store-return-remaining-display');
    if (rEl) rEl.textContent = `${fmtQty(rem)} ${unit}`;

    const now = new Date();
    const dEl = document.getElementById('store-return-date');
    const tmEl = document.getElementById('store-return-time');
    const qEl = document.getElementById('store-return-qty');
    if (dEl) dEl.value = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    if (tmEl) tmEl.value = `${String(now.getHours()).padStart(2, '0')}:${String(now.getMinutes()).padStart(2, '0')}`;
    if (qEl) { qEl.value = String(rem); qEl.max = String(rem); }

    ['err-store-return-date', 'err-store-return-time', 'err-store-return-qty'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.textContent = '';
    });

    const btn = document.getElementById('btn-confirm-store-return');
    if (btn) { btn.disabled = false; btn.textContent = 'تأكيد إرجاع المعدة'; }
    const m = document.getElementById('storage-store-return-modal');
    if (m) m.style.display = 'flex';
  };

  proto.submitStoreReturn = async function () {
    if (this.isReturningStoreItem) return;
    const issueId = Number(document.getElementById('store-return-issue-id')?.value);
    const dateVal = document.getElementById('store-return-date')?.value || '';
    const timeVal = document.getElementById('store-return-time')?.value || '';
    const qtyRaw = document.getElementById('store-return-qty')?.value || '';
    const notes = document.getElementById('store-return-notes')?.value?.trim() || '';

    const setErr = (id, msg) => { const el = document.getElementById(id); if (el) el.textContent = msg; };
    ['err-store-return-date', 'err-store-return-time', 'err-store-return-qty'].forEach(id => setErr(id, ''));

    let ok = true;
    const qty = Number(qtyRaw);
    if (!dateVal) { setErr('err-store-return-date', 'تاريخ الإرجاع الفعلي مطلوب.'); ok = false; }
    if (!timeVal) { setErr('err-store-return-time', 'وقت الإرجاع الفعلي مطلوب.'); ok = false; }
    if (!Number.isFinite(qty) || qty <= 0) { setErr('err-store-return-qty', 'الكمية المرتجعة يجب أن تكون أكبر من صفر.'); ok = false; }
    else if (qty > (this._activeReturnMax || 0)) {
      setErr('err-store-return-qty', `لا يمكن إرجاع أكثر من المتبقي لدى الموظف (${fmtQty(this._activeReturnMax)}).`);
      ok = false;
    }
    if (!ok) return;

    this.isReturningStoreItem = true;
    const btn = document.getElementById('btn-confirm-store-return');
    if (btn) { btn.disabled = true; btn.textContent = 'جاري التسجيل...'; }

    try {
      const res = await ChatApi.returnWarehouseBorrowedItem(issueId, {
        returnedQuantity: qty,
        returnedAt: `${dateVal}T${timeVal}:00`,
        notes: notes || null,
        clientRequestId: this.currentStoreReturnRequestId
      });
      if (!res || !res.success) {
        this.showToast?.(res?.message || 'تعذر تسجيل الإرجاع.', true);
        return;
      }
      this.closeStoreModal('storage-store-return-modal');
      this.showToast?.(res.message || 'تم تسجيل إرجاع المعدة بنجاح');
      if (this.activeStoreTab === 'issues') await this.loadStoreIssues();
      else if (this.activeStoreTab === 'employee-borrows') await this.loadEmployeeBorrows();
      await this.loadStoreInventory();
      this.loadStoreHubBadges();
    } catch (ex) {
      this.showToast?.(ex.message || 'حدث خطأ أثناء تسجيل الإرجاع.', true);
    } finally {
      this.isReturningStoreItem = false;
      if (btn) { btn.disabled = false; btn.textContent = 'تأكيد إرجاع المعدة'; }
    }
  };

  proto.openStoreAdjustModal = function (itemId) {
    const item = (this.storeItems || []).find(i => i.id === itemId);
    if (!item) return;

    this.isAdjustingStoreItem = false;
    this.currentStoreAdjRequestId = newReqId();
    document.getElementById('store-adjust-form')?.reset();
    document.getElementById('store-adj-item-id').value = String(item.id);
    document.getElementById('store-adj-direction-wrap').style.display = 'none';

    const titleEl = document.getElementById('store-adj-item-title');
    if (titleEl) titleEl.textContent = item.itemName;
    const statsEl = document.getElementById('store-adj-current-stats');
    if (statsEl) {
      statsEl.textContent = `إجمالي الكمية: ${fmtQty(item.totalQuantity)} • المتاح: ${fmtQty(item.availableQuantity)} • المستعار: ${fmtQty(item.borrowedQuantity)} • المستخدم نهائياً: ${fmtQty(item.issuedQuantity)} (${item.unit})`;
    }

    const now = new Date();
    const dEl = document.getElementById('store-adj-date');
    const tEl = document.getElementById('store-adj-time');
    if (dEl) dEl.value = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    if (tEl) tEl.value = `${String(now.getHours()).padStart(2, '0')}:${String(now.getMinutes()).padStart(2, '0')}`;

    ['err-store-adj-qty', 'err-store-adj-resp', 'err-store-adj-reason'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.textContent = '';
    });

    const btn = document.getElementById('btn-confirm-store-adj');
    if (btn) { btn.disabled = false; btn.textContent = 'حفظ التسوية'; }
    const m = document.getElementById('storage-store-adjust-modal');
    if (m) m.style.display = 'flex';
  };

  proto.submitStoreAdjustment = async function () {
    if (this.isAdjustingStoreItem) return;
    const itemId = Number(document.getElementById('store-adj-item-id')?.value);
    const adjType = document.getElementById('store-adj-type')?.value || '';
    const qtyRaw = document.getElementById('store-adj-qty')?.value || '';
    const dirVal = document.getElementById('store-adj-direction')?.value || 'INCREASE';
    const dateVal = document.getElementById('store-adj-date')?.value || '';
    const timeVal = document.getElementById('store-adj-time')?.value || '';
    const respSel = document.getElementById('store-adj-resp-select');
    const respKey = respSel?.value || '';
    const respParsed = parseEmployeeSelectionKey(respKey);
    const respEmpObj = this._findStoreEmployeeByKey(respKey);
    const respEmpId = respParsed.userId || respEmpObj?.userId || null;
    const respEmpName = respEmpObj?.fullName || (respSel && respSel.selectedIndex > 0 ? respSel.options[respSel.selectedIndex].text.split(' (')[0] : '');
    const reason = document.getElementById('store-adj-reason')?.value?.trim() || '';

    const setErr = (id, msg) => { const el = document.getElementById(id); if (el) el.textContent = msg; };
    ['err-store-adj-qty', 'err-store-adj-resp', 'err-store-adj-reason'].forEach(id => setErr(id, ''));

    let ok = true;
    const qty = Number(qtyRaw);
    if (!Number.isFinite(qty) || qty <= 0) { setErr('err-store-adj-qty', 'الكمية يجب أن تكون أكبر من صفر.'); ok = false; }
    if (!respKey) { setErr('err-store-adj-resp', 'يرجى اختيار الموظف المسؤول.'); ok = false; }
    if (!reason) { setErr('err-store-adj-reason', 'سبب التسوية مطلوب.'); ok = false; }
    if (!ok) return;

    this.isAdjustingStoreItem = true;
    const btn = document.getElementById('btn-confirm-store-adj');
    if (btn) { btn.disabled = true; btn.textContent = 'جاري الحفظ...'; }

    try {
      const res = await ChatApi.adjustWarehouseStoreItem(itemId, {
        adjustmentType: adjType,
        quantity: qty,
        correctionDirection: adjType === 'PHYSICAL_CORRECTION' ? dirVal : null,
        adjustmentAt: `${dateVal}T${timeVal}:00`,
        reason,
        responsibleEmployeeUserId: respEmpId,
        responsibleEmployeeName: respEmpName,
        clientRequestId: this.currentStoreAdjRequestId
      });
      if (!res || !res.success) {
        this.showToast?.(res?.message || 'تعذر تسجيل التسوية.', true);
        return;
      }
      this.closeStoreModal('storage-store-adjust-modal');
      this.showToast?.(res.message || 'تم تسجيل تسوية المخزون بنجاح');
      await this.loadStoreInventory();
      this.loadStoreHubBadges();
    } catch (ex) {
      this.showToast?.(ex.message || 'حدث خطأ أثناء التسوية.', true);
    } finally {
      this.isAdjustingStoreItem = false;
      if (btn) { btn.disabled = false; btn.textContent = 'حفظ التسوية'; }
    }
  };

  // Bind store events immediately since StorageApp instantiated synchronously earlier
  app.bindStoreEvents();
  if (document.getElementById('storage-hub-cards-view')) {
    app.loadStoreHubBadges();
  }
})();
