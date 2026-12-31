/* ==========================================================================
   FACESTONE IT ADMINISTRATOR ACCOUNT MANAGEMENT DASHBOARD (Rashad / IT)
   Restricted exclusively to IT Administrator role (enforced on backend).
   ========================================================================== */

(function () {
  'use strict';

  class ItAccountManagementApp {
    constructor() {
      this.initialized = false;
      this.users = [];
      this.metadata = { roles: [], departments: [] };
      this.auditLogs = [];
      this.activeUserForAction = null;
      this.roleLabelMap = {};

      // Company Attachments state (Rashad-only)
      this.activeItSubView = 'overview';
      this.hasAttachmentsAccess = false;
      this.attItems = [];
      this.attPage = 1;
      this.attTotalPages = 1;
      this.attFiltersLoaded = false;
      this.activePreviewBlobUrl = null;
      this.activePreviewItem = null;

      // Global Transaction History state (All Admin / IT users, Read-Only)
      this.txItems = [];
      this.txPage = 1;
      this.txTotalPages = 1;
      this.txFiltersLoaded = false;
      this.activeTxDetail = null;
    }

    init() {
      if (this.initialized) return;
      this.bindElements();
      this.bindEvents();
      this.initialized = true;
    }

    bindElements() {
      this.root = document.getElementById('it-admin-page-root');
      this.userNameEl = document.getElementById('it-admin-user-name');
      this.userRoleEl = document.getElementById('it-admin-user-role');
      this.userAvatarEl = document.getElementById('it-admin-user-avatar');

      // KPIs
      this.kpiTotal = document.getElementById('it-kpi-total');
      this.kpiActive = document.getElementById('it-kpi-active');
      this.kpiSuspended = document.getElementById('it-kpi-suspended');
      this.kpiPendingPwd = document.getElementById('it-kpi-pending-pwd');

      // Filters
      this.searchInput = document.getElementById('it-filter-search');
      this.deptFilter = document.getElementById('it-filter-department');
      this.roleFilter = document.getElementById('it-filter-role');
      this.statusFilter = document.getElementById('it-filter-status');
      this.btnRefresh = document.getElementById('it-btn-refresh');
      this.btnCreateOpen = document.getElementById('it-btn-open-create');

      // Tables
      this.usersTbody = document.getElementById('it-users-tbody');
      this.auditTbody = document.getElementById('it-audit-logs-tbody');

      // Create / Edit Modal
      this.accountModal = document.getElementById('it-account-modal');
      this.accountModalTitle = document.getElementById('it-account-modal-title');
      this.accountForm = document.getElementById('it-account-form');
      this.accIdInput = document.getElementById('it-acc-id');
      this.accFullName = document.getElementById('it-acc-fullname');
      this.accUsername = document.getElementById('it-acc-username');
      this.accEmail = document.getElementById('it-acc-email');
      this.accPhone = document.getElementById('it-acc-phone');
      this.accRole = document.getElementById('it-acc-role');
      this.accDepartment = document.getElementById('it-acc-department');
      this.accPasswordGroup = document.getElementById('it-acc-password-group');
      this.accPassword = document.getElementById('it-acc-password');
      this.accMustChangeGroup = document.getElementById('it-acc-mustchange-group');
      this.accMustChange = document.getElementById('it-acc-mustchange');
      this.btnGenAccPwd = document.getElementById('it-btn-gen-acc-pwd');

      // Reset Password Modal
      this.resetPwdModal = document.getElementById('it-reset-pwd-modal');
      this.resetPwdForm = document.getElementById('it-reset-pwd-form');
      this.resetPwdTargetInfo = document.getElementById('it-reset-pwd-target-info');
      this.resetPwdInput = document.getElementById('it-reset-pwd-input');
      this.resetPwdConfirm = document.getElementById('it-reset-pwd-confirm');
      this.resetPwdRequireChange = document.getElementById('it-reset-pwd-require-change');
      this.btnGenResetPwd = document.getElementById('it-btn-gen-reset-pwd');

      // Suspend Modal
      this.suspendModal = document.getElementById('it-suspend-modal');
      this.suspendForm = document.getElementById('it-suspend-form');
      this.suspendTargetInfo = document.getElementById('it-suspend-target-info');
      this.suspendReason = document.getElementById('it-suspend-reason');

      // Delete Modal
      this.deleteModal = document.getElementById('it-delete-modal');
      this.deleteTargetInfo = document.getElementById('it-delete-target-info');
      this.btnConfirmDelete = document.getElementById('it-btn-confirm-delete');

      // Company Attachments Card & View
      this.overviewView = document.getElementById('it-admin-overview-view');
      this.attachmentsView = document.getElementById('it-attachments-view');
      this.attachmentsCard = document.getElementById('card-it-all-attachments');
      this.attachmentsCardBadge = document.getElementById('it-att-card-count-badge');
      this.attTbody = document.getElementById('it-att-tbody');
      this.attSearchInput = document.getElementById('it-att-filter-search');
      this.attDeptFilter = document.getElementById('it-att-filter-department');
      this.attFileTypeFilter = document.getElementById('it-att-filter-filetype');
      this.attSourceFilter = document.getElementById('it-att-filter-sourcetype');
      this.attDateFrom = document.getElementById('it-att-filter-date-from');
      this.attDateTo = document.getElementById('it-att-filter-date-to');
      this.attPageSize = document.getElementById('it-att-page-size');
      this.attPageInfo = document.getElementById('it-att-page-info');
      this.attBtnPrev = document.getElementById('it-att-btn-prev');
      this.attBtnNext = document.getElementById('it-att-btn-next');
      this.attPreviewModal = document.getElementById('it-att-preview-modal');
      this.attPreviewIframe = document.getElementById('it-att-preview-iframe');
      this.attPreviewImg = document.getElementById('it-att-preview-img');
      this.attPreviewStatus = document.getElementById('it-att-preview-status');

      // Global Transaction History elements
      this.transactionsCard = document.getElementById('card-it-all-transactions');
      this.transactionsCardBadge = document.getElementById('it-tx-card-count-badge');
      this.transactionsView = document.getElementById('it-transactions-view');
      this.txTbody = document.getElementById('it-tx-tbody');
      this.txSearch = document.getElementById('it-tx-filter-search');
      this.txDept = document.getElementById('it-tx-filter-dept');
      this.txType = document.getElementById('it-tx-filter-type');
      this.txStatus = document.getElementById('it-tx-filter-status');
      this.txEmployee = document.getElementById('it-tx-filter-employee');
      this.txHasAtt = document.getElementById('it-tx-filter-has-att');
      this.txRef = document.getElementById('it-tx-filter-ref');
      this.txShipment = document.getElementById('it-tx-filter-shipment');
      this.txBatch = document.getElementById('it-tx-filter-batch');
      this.txMaterial = document.getElementById('it-tx-filter-material');
      this.txDateFrom = document.getElementById('it-tx-filter-date-from');
      this.txDateTo = document.getElementById('it-tx-filter-date-to');
      this.txPageSize = document.getElementById('it-tx-page-size');
      this.txPageInfo = document.getElementById('it-tx-page-info');
      this.txBtnPrev = document.getElementById('it-tx-btn-prev');
      this.txBtnNext = document.getElementById('it-tx-btn-next');
      this.txDrawerBackdrop = document.getElementById('it-tx-drawer-backdrop');
      this.txDrawerBody = document.getElementById('it-tx-drawer-body');
    }

    bindEvents() {
      this.searchInput?.addEventListener('input', () => this.loadUsers());
      this.deptFilter?.addEventListener('change', () => this.loadUsers());
      this.roleFilter?.addEventListener('change', () => this.loadUsers());
      this.statusFilter?.addEventListener('change', () => this.loadUsers());

      this.btnRefresh?.addEventListener('click', () => this.loadData());
      this.btnCreateOpen?.addEventListener('click', () => this.openCreateModal());

      this.accRole?.addEventListener('change', () => {
        const selectedRole = this.accRole.value;
        const meta = this.metadata.roles.find(r => r.value === selectedRole);
        if (meta && meta.defaultDepartment && this.accDepartment) {
          this.accDepartment.value = meta.defaultDepartment;
        }
      });

      this.btnGenAccPwd?.addEventListener('click', () => {
        const generated = this.generateMemorablePassword();
        if (this.accPassword) {
          this.accPassword.type = 'text';
          this.accPassword.value = generated;
        }
        this.notify('تم توليد كلمة مرور أولية آمنة (يمكنك نسخها ومشاركتها مع الموظف لمرة واحدة).', 'info');
      });

      this.btnGenResetPwd?.addEventListener('click', () => {
        const generated = this.generateMemorablePassword();
        if (this.resetPwdInput) {
          this.resetPwdInput.type = 'text';
          this.resetPwdInput.value = generated;
        }
        if (this.resetPwdConfirm) {
          this.resetPwdConfirm.type = 'text';
          this.resetPwdConfirm.value = generated;
        }
        this.notify('تم توليد كلمة مرور مؤقتة آمنة لإعادة الضبط.', 'info');
      });

      document.getElementById('it-account-modal-close')?.addEventListener('click', () => this.closeModal('it-account-modal'));
      document.getElementById('it-account-modal-cancel')?.addEventListener('click', () => this.closeModal('it-account-modal'));
      this.accountForm?.addEventListener('submit', (e) => {
        e.preventDefault();
        this.handleSaveAccount();
      });

      document.getElementById('it-reset-pwd-close')?.addEventListener('click', () => this.closeModal('it-reset-pwd-modal'));
      document.getElementById('it-reset-pwd-cancel')?.addEventListener('click', () => this.closeModal('it-reset-pwd-modal'));
      this.resetPwdForm?.addEventListener('submit', (e) => {
        e.preventDefault();
        this.handleResetPasswordSubmit();
      });

      document.getElementById('it-suspend-close')?.addEventListener('click', () => this.closeModal('it-suspend-modal'));
      document.getElementById('it-suspend-cancel')?.addEventListener('click', () => this.closeModal('it-suspend-modal'));
      this.suspendForm?.addEventListener('submit', (e) => {
        e.preventDefault();
        this.handleSuspendSubmit();
      });

      document.getElementById('it-delete-close')?.addEventListener('click', () => this.closeModal('it-delete-modal'));
      document.getElementById('it-delete-cancel')?.addEventListener('click', () => this.closeModal('it-delete-modal'));
      this.btnConfirmDelete?.addEventListener('click', () => this.handleDeleteConfirmed());

      // Company Attachments Navigation & Filters
      const openAttachmentsHandler = (e) => {
        if (e.type === 'keydown' && e.key !== 'Enter' && e.key !== ' ') return;
        if (e.type === 'keydown') e.preventDefault();
        this.showAttachmentsView();
      };
      this.attachmentsCard?.addEventListener('click', openAttachmentsHandler);
      this.attachmentsCard?.addEventListener('keydown', openAttachmentsHandler);
      document.getElementById('btn-enter-it-attachments')?.addEventListener('click', (e) => {
        e.stopPropagation();
        this.showAttachmentsView();
      });
      document.getElementById('btn-it-attachments-back')?.addEventListener('click', () => this.showOverviewView());
      document.getElementById('it-att-btn-refresh')?.addEventListener('click', () => this.loadCompanyAttachments(false));

      let attSearchTimer = null;
      this.attSearchInput?.addEventListener('input', () => {
        clearTimeout(attSearchTimer);
        attSearchTimer = setTimeout(() => {
          this.attPage = 1;
          this.loadCompanyAttachments(false);
        }, 280);
      });

      [this.attDeptFilter, this.attFileTypeFilter, this.attSourceFilter, this.attDateFrom, this.attDateTo].forEach(el => {
        el?.addEventListener('change', () => {
          this.attPage = 1;
          this.loadCompanyAttachments(false);
        });
      });

      this.attPageSize?.addEventListener('change', () => {
        this.attPage = 1;
        this.loadCompanyAttachments(false);
      });

      document.getElementById('it-att-btn-clear-filters')?.addEventListener('click', () => {
        if (this.attSearchInput) this.attSearchInput.value = '';
        if (this.attDeptFilter) this.attDeptFilter.value = 'ALL';
        if (this.attFileTypeFilter) this.attFileTypeFilter.value = 'ALL';
        if (this.attSourceFilter) this.attSourceFilter.value = 'ALL';
        if (this.attDateFrom) this.attDateFrom.value = '';
        if (this.attDateTo) this.attDateTo.value = '';
        this.attPage = 1;
        this.loadCompanyAttachments(false);
      });

      this.attBtnPrev?.addEventListener('click', () => {
        if (this.attPage > 1) {
          this.attPage--;
          this.loadCompanyAttachments(false);
        }
      });

      this.attBtnNext?.addEventListener('click', () => {
        if (this.attPage < this.attTotalPages) {
          this.attPage++;
          this.loadCompanyAttachments(false);
        }
      });

      // Row actions delegation
      this.attTbody?.addEventListener('click', (e) => {
        const btn = e.target.closest('button[data-att-action]');
        if (!btn) return;
        const action = btn.getAttribute('data-att-action');
        const key = btn.getAttribute('data-att-key');
        const item = this.attItems.find(x => x.key === key);
        if (!item) return;

        if (action === 'preview') this.openAttachmentPreview(item);
        else if (action === 'download') this.downloadOriginalAttachment(item);
        else if (action === 'source' && item.sourceRoute) this.openSourceRoute(item.sourceRoute);
      });

      // Preview Modal controls
      document.getElementById('it-att-preview-close')?.addEventListener('click', () => this.closePreviewModal());
      document.getElementById('it-att-preview-cancel')?.addEventListener('click', () => this.closePreviewModal());
      this.attPreviewModal?.addEventListener('click', (e) => {
        if (e.target === this.attPreviewModal) this.closePreviewModal();
      });
      document.getElementById('it-att-modal-download-btn')?.addEventListener('click', () => {
        if (this.activePreviewItem) this.downloadOriginalAttachment(this.activePreviewItem);
      });
      document.getElementById('it-att-modal-source-btn')?.addEventListener('click', () => {
        if (this.activePreviewItem?.sourceRoute) {
          const route = this.activePreviewItem.sourceRoute;
          this.closePreviewModal();
          this.openSourceRoute(route);
        }
      });

      // Global Transaction History navigation & filters
      const openTxHandler = (e) => {
        if (e.type === 'keydown' && e.key !== 'Enter' && e.key !== ' ') return;
        if (e.type === 'keydown') e.preventDefault();
        this.showTransactionsView();
      };
      this.transactionsCard?.addEventListener('click', openTxHandler);
      this.transactionsCard?.addEventListener('keydown', openTxHandler);
      document.getElementById('btn-enter-it-transactions')?.addEventListener('click', (e) => {
        e.stopPropagation();
        this.showTransactionsView();
      });
      document.getElementById('btn-it-tx-back')?.addEventListener('click', () => this.showOverviewView());
      document.getElementById('it-tx-btn-refresh')?.addEventListener('click', () => this.loadTransactions(true));

      let txTimer = null;
      const debouncedTx = () => {
        clearTimeout(txTimer);
        txTimer = setTimeout(() => {
          this.txPage = 1;
          this.loadTransactions(false);
        }, 260);
      };
      [this.txSearch, this.txRef, this.txShipment, this.txBatch, this.txMaterial].forEach(el => {
        el?.addEventListener('input', debouncedTx);
      });
      [this.txDept, this.txType, this.txStatus, this.txEmployee, this.txHasAtt, this.txDateFrom, this.txDateTo].forEach(el => {
        el?.addEventListener('change', () => {
          this.txPage = 1;
          this.loadTransactions(false);
        });
      });
      this.txPageSize?.addEventListener('change', () => {
        this.txPage = 1;
        this.loadTransactions(false);
      });
      document.getElementById('it-tx-btn-clear')?.addEventListener('click', () => {
        [this.txSearch, this.txRef, this.txShipment, this.txBatch, this.txMaterial, this.txDateFrom, this.txDateTo].forEach(el => {
          if (el) el.value = '';
        });
        [this.txDept, this.txType, this.txStatus, this.txEmployee, this.txHasAtt].forEach(el => {
          if (el) el.value = 'ALL';
        });
        this.txPage = 1;
        this.loadTransactions(false);
      });
      this.txBtnPrev?.addEventListener('click', () => {
        if (this.txPage > 1) {
          this.txPage--;
          this.loadTransactions(false);
        }
      });
      this.txBtnNext?.addEventListener('click', () => {
        if (this.txPage < this.txTotalPages) {
          this.txPage++;
          this.loadTransactions(false);
        }
      });

      this.txTbody?.addEventListener('click', (e) => {
        const delBtn = e.target.closest('button[data-tx-delete-key]');
        if (delBtn) {
          e.stopPropagation();
          const delKey = delBtn.getAttribute('data-tx-delete-key');
          if (delKey) this.openDeleteTxModal(delKey);
          return;
        }
        const row = e.target.closest('tr[data-tx-key]');
        if (!row) return;
        const key = row.getAttribute('data-tx-key');
        if (key) this.openTransactionDrawer(key);
      });

      document.getElementById('it-tx-drawer-delete-btn')?.addEventListener('click', () => {
        if (this.activeTxDetail?.key) this.openDeleteTxModal(this.activeTxDetail.key);
      });

      // Clear All Website Data & Backups controls
      document.getElementById('btn-it-open-clear-all')?.addEventListener('click', () => this.openClearAllModal());
      document.getElementById('it-clear-all-close')?.addEventListener('click', () => this.closeModal('it-clear-all-modal'));
      document.getElementById('it-clear-all-cancel')?.addEventListener('click', () => this.closeModal('it-clear-all-modal'));
      document.getElementById('it-clear-all-phrase')?.addEventListener('input', () => this.syncClearAllConfirmState());
      document.getElementById('it-clear-all-final-chk')?.addEventListener('change', () => this.syncClearAllConfirmState());
      document.getElementById('it-clear-all-confirm-btn')?.addEventListener('click', () => this.executeClearAllData());

      document.getElementById('btn-it-open-backups')?.addEventListener('click', () => this.openBackupsModal());
      document.getElementById('it-backups-close')?.addEventListener('click', () => this.closeModal('it-backups-modal'));
      document.getElementById('it-backups-ok')?.addEventListener('click', () => this.closeModal('it-backups-modal'));

      // Individual Transaction Delete Modal controls
      document.getElementById('it-tx-delete-close')?.addEventListener('click', () => this.closeModal('it-tx-delete-modal'));
      document.getElementById('it-tx-delete-cancel')?.addEventListener('click', () => this.closeModal('it-tx-delete-modal'));
      document.getElementById('it-tx-delete-confirm-chk')?.addEventListener('change', () => this.syncDeleteTxConfirmState());
      document.getElementById('it-tx-delete-confirm-btn')?.addEventListener('click', () => this.executeDeleteTransaction());

      document.getElementById('it-tx-drawer-close')?.addEventListener('click', () => this.closeTransactionDrawer());
      this.txDrawerBackdrop?.addEventListener('click', (e) => {
        if (e.target === this.txDrawerBackdrop) this.closeTransactionDrawer();
      });
      document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape') {
          if (document.getElementById('it-tx-delete-modal')?.style.display === 'flex') this.closeModal('it-tx-delete-modal');
          else if (document.getElementById('it-clear-all-modal')?.style.display === 'flex') this.closeModal('it-clear-all-modal');
          else if (document.getElementById('it-backups-modal')?.style.display === 'flex') this.closeModal('it-backups-modal');
          else if (this.attPreviewModal?.style.display === 'flex') this.closePreviewModal();
          else if (this.txDrawerBackdrop?.classList.contains('open')) this.closeTransactionDrawer();
        }
      });
    }

    updateUserBadge(user) {
      if (!user) return;
      if (this.userNameEl) this.userNameEl.textContent = user.fullName || user.username || 'IT Administrator';
      if (this.userRoleEl) this.userRoleEl.textContent = 'مسؤول تقنية المعلومات والحسابات (IT)';
      if (this.userAvatarEl) {
        const initials = (user.fullName || user.username || 'IT')
          .split(' ').map(w => w[0]).slice(0, 2).join('').toUpperCase();
        this.userAvatarEl.textContent = initials || 'IT';
      }
    }

    async loadData() {
      this.init();
      await this.loadMetadata();
      await Promise.all([
        this.loadUsers(),
        this.loadAuditLogs(),
        this.checkCompanyAttachmentsCard(),
        this.refreshTransactionsCardBadge()
      ]);
    }

    async handleRoute(subRoute) {
      this.init();
      const route = (subRoute || window.location.pathname || '/it-admin').toLowerCase();
      if (route.includes('/it-admin/transactions')) {
        await this.showTransactionsView(false);
      } else if (route.includes('/it-admin/attachments')) {
        await this.showAttachmentsView(false);
      } else {
        await this.showOverviewView(false);
      }
    }

    async showOverviewView(pushRoute = true) {
      this.activeItSubView = 'overview';
      if (this.overviewView) this.overviewView.style.display = 'block';
      if (this.attachmentsView) this.attachmentsView.style.display = 'none';
      if (this.transactionsView) this.transactionsView.style.display = 'none';
      if (pushRoute && window.location.pathname !== '/it-admin') {
        history.pushState({ view: 'it-admin', subRoute: '/it-admin' }, '', '/it-admin');
      }
      await this.loadData();
    }

    async showTransactionsView(pushRoute = true) {
      this.init();
      this.activeItSubView = 'transactions';
      if (this.overviewView) this.overviewView.style.display = 'none';
      if (this.attachmentsView) this.attachmentsView.style.display = 'none';
      if (this.transactionsView) this.transactionsView.style.display = 'block';
      if (pushRoute && window.location.pathname !== '/it-admin/transactions') {
        history.pushState({ view: 'it-admin', subRoute: '/it-admin/transactions' }, '', '/it-admin/transactions');
      }
      this.txPage = 1;
      await this.loadTransactions(true);
    }

    async refreshTransactionsCardBadge() {
      if (!this.transactionsCardBadge) return;
      try {
        const res = await window.ChatApi.getItTransactions({ page: 1, pageSize: 1 });
        if (res && res.success && res.data) {
          this.transactionsCardBadge.textContent = `${res.data.overallTotalCount ?? 0} عملية`;
        }
      } catch {
        this.transactionsCardBadge.textContent = 'سجل موحد';
      }
    }

    async loadTransactions(refreshDropdowns = false) {
      if (!this.txTbody) return;
      this.txTbody.innerHTML = '<tr><td colspan="13" style="text-align:center; padding:2rem; color:#64748B;">جاري تحميل جميع العمليات من كافة الأقسام...</td></tr>';
      try {
        const res = await window.ChatApi.getItTransactions({
          search: this.txSearch?.value || '',
          department: this.txDept?.value || 'ALL',
          transactionType: this.txType?.value || 'ALL',
          status: this.txStatus?.value || 'ALL',
          employee: this.txEmployee?.value || 'ALL',
          hasAttachments: this.txHasAtt?.value || 'ALL',
          referenceNumber: this.txRef?.value || '',
          shipmentNumber: this.txShipment?.value || '',
          batchNumber: this.txBatch?.value || '',
          material: this.txMaterial?.value || '',
          dateFrom: this.txDateFrom?.value || '',
          dateTo: this.txDateTo?.value || '',
          page: this.txPage,
          pageSize: Number(this.txPageSize?.value || 25)
        });
        if (!res || !res.success || !res.data) {
          this.txTbody.innerHTML = `<tr><td colspan="13" style="text-align:center; padding:2rem; color:#DC2626;">${this.escape(res?.message || 'تعذر تحميل سجل العمليات.')}</td></tr>`;
          return;
        }
        const d = res.data;
        this.txItems = Array.isArray(d.items) ? d.items : [];
        this.txPage = d.page || 1;
        this.txTotalPages = d.totalPages || 1;

        const setText = (id, v) => { const el = document.getElementById(id); if (el) el.textContent = String(v ?? 0); };
        setText('it-tx-kpi-filtered', d.totalCount);
        setText('it-tx-kpi-overall', d.overallTotalCount);
        setText('it-tx-kpi-with-att', d.withAttachmentsCount);
        setText('it-tx-kpi-without-att', d.withoutAttachmentsCount);

        if (refreshDropdowns || !this.txFiltersLoaded) {
          this.populateTxDropdowns(d);
          this.txFiltersLoaded = true;
        }
        if (this.txPageInfo) {
          this.txPageInfo.textContent = `صفحة ${this.txPage} من ${this.txTotalPages} (إجمالي النتائج: ${d.totalCount ?? 0})`;
        }
        if (this.txBtnPrev) this.txBtnPrev.disabled = this.txPage <= 1;
        if (this.txBtnNext) this.txBtnNext.disabled = this.txPage >= this.txTotalPages;
        this.renderTransactionsTable();
      } catch (err) {
        console.error('[IT Transactions] Error:', err);
        this.txTbody.innerHTML = '<tr><td colspan="13" style="text-align:center; padding:2rem; color:#DC2626;">حدث خطأ أثناء الاتصال بالخادم.</td></tr>';
      }
    }

    populateTxDropdowns(d) {
      const fill = (el, allLabel, items) => {
        if (!el) return;
        const cur = el.value || 'ALL';
        el.innerHTML = `<option value="ALL">${allLabel}</option>` +
          (items || []).map(x => `<option value="${this.escape(x.value)}">${this.escape(x.labelAr)} (${x.count})</option>`).join('');
        el.value = cur;
      };
      fill(this.txDept, 'كل الأقسام', d.availableDepartments);
      fill(this.txType, 'كل أنواع العمليات', d.availableTransactionTypes);
      fill(this.txStatus, 'كل الحالات', d.availableStatuses);
      if (this.txEmployee) {
        const cur = this.txEmployee.value || 'ALL';
        this.txEmployee.innerHTML = '<option value="ALL">كل الموظفين</option>' +
          (d.availableEmployees || []).map(name => `<option value="${this.escape(name)}">${this.escape(name)}</option>`).join('');
        this.txEmployee.value = cur;
      }
    }

    txStatusBadgeHtml(status, statusAr) {
      const st = String(status || '').toUpperCase();
      let cls = 'it-badge-inactive';
      if (['APPROVED', 'ACCEPTED', 'COMPLETED', 'CONFORMS', 'COMPLY', 'MEETS_REQUIREMENTS', 'FULLY_IMPORTED', 'PAID'].includes(st)) cls = 'it-badge-active';
      else if (['REJECTED', 'ALL_BATCHES_REJECTED', 'NON_CONFORMING', 'DOES_NOT_MEET'].includes(st)) cls = 'it-badge-suspended';
      else if (['PENDING', 'PENDING_INSPECTION', 'IN_PROGRESS', 'INSPECTION_IN_PROGRESS', 'PARTIALLY_IMPORTED', 'AWAITING_INSPECTION', 'AWAITING_QOC_INSPECTION', 'AVAILABLE_FOR_IMPORT', 'LENT'].includes(st)) cls = 'it-badge-warn';
      return `<span class="it-badge ${cls}">${this.escape(statusAr || status || '—')}</span>`;
    }

    renderTransactionsTable() {
      if (!this.txTbody) return;
      if (!this.txItems.length) {
        this.txTbody.innerHTML = '<tr><td colspan="13" style="text-align:center; padding:2.5rem; color:#64748B;">لا توجد عمليات مطابقة لمعايير البحث الحالية.</td></tr>';
        return;
      }
      this.txTbody.innerHTML = this.txItems.map(it => {
        const qtyStr = it.quantity != null ? `${Number(it.quantity).toLocaleString('en-US', { maximumFractionDigits: 3 })} ${it.unit || ''}`.trim() : '—';
        const attBadge = it.attachmentsCount > 0
          ? `<span class="it-badge" style="background:#DBEAFE; color:#1E40AF;">📎 ${it.attachmentsCount}</span>`
          : '<span style="color:#94A3B8; font-size:0.78rem;">0</span>';
        return `
          <tr class="it-tx-row" data-tx-key="${this.escape(it.key)}" title="اضغط لعرض التفاصيل والمرفقات">
            <td><span style="font-family:monospace; font-weight:800; color:#0F2A5C;">${this.escape(it.transactionId)}</span></td>
            <td><strong>${this.escape(it.transactionTypeAr)}</strong></td>
            <td><span class="it-badge" style="background:#EEF2FF; color:#1E40AF;">${this.escape(it.departmentAr)}</span></td>
            <td>${this.escape(it.employee || '—')}</td>
            <td style="font-family:monospace; font-size:0.8rem;">${this.escape(it.referenceNumber || '—')}</td>
            <td style="font-family:monospace; font-size:0.8rem;">${this.escape(it.shipmentNumber || '—')}</td>
            <td style="font-family:monospace; font-size:0.8rem;">${this.escape(it.batchNumber || '—')}</td>
            <td style="max-width:190px; font-size:0.8rem;">${this.escape(it.materialOrProduct || '—')}</td>
            <td style="white-space:nowrap; font-weight:700;">${this.escape(qtyStr)}</td>
            <td>${this.txStatusBadgeHtml(it.status, it.statusAr)}</td>
            <td style="white-space:nowrap; font-size:0.78rem; color:#475569;">${this.escape(this.formatDateTime(it.createdAt))}</td>
            <td style="text-align:center;">${attBadge}</td>
            <td class="it-tx-sticky-action" style="white-space:nowrap; text-align:center;">
              <button type="button" class="it-action-btn" data-tx-delete-key="${this.escape(it.key)}" style="background:#FEF2F2; border-color:#FCA5A5; color:#B91C1C; font-weight:800; padding:4px 9px; font-size:0.76rem;" title="حذف هذه العملية">🗑️ حذف العملية</button>
            </td>
          </tr>
        `;
      }).join('');
    }

    async openTransactionDrawer(key) {
      if (!this.txDrawerBackdrop || !this.txDrawerBody) return;
      this.txDrawerBackdrop.classList.add('open');
      this.txDrawerBody.innerHTML = '<div style="text-align:center; padding:2.5rem; color:#64748B;">جاري تحميل بيانات العملية والمرفقات...</div>';
      document.getElementById('it-tx-drawer-id').textContent = '...';
      document.getElementById('it-tx-drawer-title').textContent = 'جاري التحميل...';
      document.getElementById('it-tx-drawer-subtitle').textContent = '';
      const drwDelBtn = document.getElementById('it-tx-drawer-delete-btn');
      if (drwDelBtn) drwDelBtn.style.display = 'none';

      try {
        const res = await window.ChatApi.getItTransactionDetail(key);
        if (!res || !res.success || !res.data) {
          this.txDrawerBody.innerHTML = `<div style="text-align:center; padding:2rem; color:#DC2626;">${this.escape(res?.message || 'تعذر تحميل تفاصيل العملية.')}</div>`;
          return;
        }
        const tx = res.data;
        this.activeTxDetail = tx;
        const drwDelBtn = document.getElementById('it-tx-drawer-delete-btn');
        if (drwDelBtn) drwDelBtn.style.display = 'inline-flex';

        document.getElementById('it-tx-drawer-id').textContent = tx.transactionId;
        document.getElementById('it-tx-drawer-title').textContent = tx.transactionTypeAr;
        document.getElementById('it-tx-drawer-subtitle').textContent = `${tx.departmentAr} • الموظف: ${tx.employee} • ${this.formatDateTime(tx.createdAt)}`;
        const stEl = document.getElementById('it-tx-drawer-status');
        if (stEl) stEl.textContent = tx.statusAr || tx.status;

        const baseFields = [
          { label: 'معرف العملية', value: tx.transactionId, isMonospace: true },
          { label: 'القسم', value: tx.departmentAr },
          { label: 'الموظف المسؤول', value: tx.employee },
          { label: 'نوع العملية', value: tx.transactionTypeAr },
          { label: 'الحالة الحالية', value: tx.statusAr },
          { label: 'تاريخ ووقت الإنشاء', value: this.formatDateTime(tx.createdAt) }
        ];
        if (tx.updatedAt) baseFields.push({ label: 'آخر تحديث', value: this.formatDateTime(tx.updatedAt) });

        const seenLabels = new Set(baseFields.map(f => f.label));
        const allFields = [...baseFields];
        (tx.fields || []).forEach(f => {
          if (f && f.value && !seenLabels.has(f.label)) {
            seenLabels.add(f.label);
            allFields.push(f);
          }
        });

        const infoHtml = `
          <div class="it-detail-section">
            <h4>📋 معلومات العملية — Transaction Information</h4>
            <div class="it-detail-grid">
              ${allFields.map(f => `
                <div class="it-detail-item">
                  <div class="it-detail-item-label">${this.escape(f.label)}</div>
                  <div class="it-detail-item-val" ${f.isMonospace ? 'style="font-family:monospace;"' : ''}>${this.escape(f.value)}</div>
                </div>
              `).join('')}
            </div>
            ${tx.notes ? `<div style="margin-top:0.75rem; padding:0.7rem 0.9rem; background:#FFFBEB; border:1px solid #FCD34D; border-radius:9px; font-size:0.84rem; color:#78350F;"><b>ملاحظات:</b> ${this.escape(tx.notes)}</div>` : ''}
          </div>
        `;

        // Related records grouped by groupTitle
        let relatedHtml = '';
        if (tx.relatedRecords && tx.relatedRecords.length > 0) {
          const groups = {};
          tx.relatedRecords.forEach(r => {
            const g = r.groupTitle || 'السجلات المرتبطة';
            if (!groups[g]) groups[g] = [];
            groups[g].push(r);
          });
          relatedHtml = Object.entries(groups).map(([title, list]) => `
            <div class="it-detail-section">
              <h4>🔗 ${this.escape(title)} (${list.length})</h4>
              <div style="display:flex; flex-direction:column; gap:0.5rem;">
                ${list.map(r => `
                  <div class="it-rel-item">
                    <div style="min-width:0; flex:1;">
                      <div style="font-weight:800; color:#0F172A; font-size:0.86rem;">${this.escape(r.primaryLabel)}</div>
                      ${r.secondaryLabel ? `<div style="font-size:0.76rem; color:#475569; margin-top:2px;">${this.escape(r.secondaryLabel)}</div>` : ''}
                    </div>
                    <div style="display:flex; align-items:center; gap:6px; flex-wrap:wrap;">
                      ${r.quantity ? `<span class="it-badge" style="background:#EFF6FF; color:#1E40AF;">${this.escape(r.quantity)}</span>` : ''}
                      ${r.status ? `<span class="it-badge it-badge-audit">${this.escape(r.status)}</span>` : ''}
                      ${r.transactionKey ? `<button type="button" class="it-rel-link" data-rel-tx="${this.escape(r.transactionKey)}">عرض العملية ←</button>` : ''}
                    </div>
                  </div>
                `).join('')}
              </div>
            </div>
          `).join('');
        }

        // Attachments section (ALWAYS visible — shows explicit empty message if none)
        const atts = tx.attachments || [];
        let attHtml = '';
        if (atts.length === 0) {
          attHtml = `
            <div class="it-detail-section">
              <h4>📎 المرفقات — Attachments (0)</h4>
              <div style="text-align:center; padding:1.5rem; background:#fff; border:1px dashed #CBD5E1; border-radius:10px; color:#64748B; font-weight:700;">
                لا توجد مرفقات لهذه العملية
              </div>
            </div>
          `;
        } else {
          attHtml = `
            <div class="it-detail-section">
              <h4>📎 المرفقات — Attachments (${atts.length})</h4>
              <div style="display:flex; flex-direction:column; gap:0.65rem;">
                ${atts.map(a => {
                  const isPdf = a.fileType === 'PDF';
                  const typeBg = isPdf ? '#FEE2E2; color:#991B1B' : (a.isPreviewable ? '#E0F2FE; color:#0369A1' : '#E2E8F0; color:#334155');
                  return `
                    <div class="it-att-card">
                      <div style="min-width:0; flex:1;">
                        <div style="display:flex; align-items:center; gap:7px; flex-wrap:wrap;">
                          <span class="it-badge" style="background:${typeBg};">${this.escape(a.fileType)}</span>
                          <strong style="color:#0F172A; font-size:0.88rem; word-break:break-word;">${this.escape(a.fileName)}</strong>
                          ${!a.fileAvailable ? '<span class="it-badge it-badge-warn">الملف غير موجود على الخادم</span>' : ''}
                        </div>
                        <div style="font-size:0.76rem; color:#64748B; margin-top:5px; line-height:1.5;">
                          ${this.escape(a.sourceLabel)} • القسم: <b>${this.escape(a.departmentAr)}</b><br>
                          رُفع بواسطة: <b>${this.escape(a.uploadedBy)}</b> • ${this.escape(this.formatDateTime(a.uploadedAt))} • الحجم: <b>${this.escape(this.formatFileSize(a.fileSizeBytes))}</b>
                        </div>
                      </div>
                      <div style="display:flex; gap:6px; flex-wrap:wrap;">
                        ${a.isPreviewable
                          ? `<button type="button" class="it-action-btn" data-tx-att="preview" data-tx-att-key="${this.escape(a.key)}" ${!a.fileAvailable ? 'disabled' : ''} style="background:#EFF6FF; border-color:#93C5FD; color:#1E40AF;">👁️ عرض</button>`
                          : `<span class="it-badge it-badge-inactive">معاينة غير مدعومة</span>`}
                        <button type="button" class="it-action-btn" data-tx-att="download" data-tx-att-key="${this.escape(a.key)}" ${!a.fileAvailable ? 'disabled' : ''} style="background:#F0FDF4; border-color:#86EFAC; color:#166534;">⬇️ تحميل</button>
                      </div>
                    </div>
                  `;
                }).join('')}
              </div>
            </div>
          `;
        }

        this.txDrawerBody.innerHTML = infoHtml + attHtml + relatedHtml;

        this.txDrawerBody.querySelectorAll('button[data-rel-tx]').forEach(btn => {
          btn.addEventListener('click', () => {
            const relKey = btn.getAttribute('data-rel-tx');
            if (relKey) this.openTransactionDrawer(relKey);
          });
        });
        this.txDrawerBody.querySelectorAll('button[data-tx-att]').forEach(btn => {
          btn.addEventListener('click', () => {
            const action = btn.getAttribute('data-tx-att');
            const attKey = btn.getAttribute('data-tx-att-key');
            const att = atts.find(x => x.key === attKey);
            if (!att) return;
            if (action === 'preview') this.openAttachmentPreview({ ...att, sourceRecordLabel: `${tx.transactionTypeAr} (${tx.transactionId})`, sourceRoute: tx.sourceRoute });
            else if (action === 'download') this.downloadOriginalAttachment(att);
          });
        });
      } catch (err) {
        console.error('[IT Transaction Detail] Error:', err);
        this.txDrawerBody.innerHTML = '<div style="text-align:center; padding:2rem; color:#DC2626;">حدث خطأ أثناء تحميل تفاصيل العملية.</div>';
      }
    }

    closeTransactionDrawer() {
      this.txDrawerBackdrop?.classList.remove('open');
      this.activeTxDetail = null;
      const drwDelBtn = document.getElementById('it-tx-drawer-delete-btn');
      if (drwDelBtn) drwDelBtn.style.display = 'none';
    }

    // =========================================================================
    // CLEAR ALL WEBSITE OPERATIONAL DATA & BACKUPS
    // =========================================================================

    async openClearAllModal() {
      const modal = document.getElementById('it-clear-all-modal');
      const loading = document.getElementById('it-clear-all-loading');
      const content = document.getElementById('it-clear-all-content');
      const errBox = document.getElementById('it-clear-all-error');
      const resBox = document.getElementById('it-clear-all-result');
      const phraseEl = document.getElementById('it-clear-all-phrase');
      const finalChk = document.getElementById('it-clear-all-final-chk');
      const bakChk = document.getElementById('it-clear-all-backup-chk');
      const reasonEl = document.getElementById('it-clear-all-reason');
      if (!modal) return;

      modal.style.display = 'flex';
      if (loading) loading.style.display = 'block';
      if (content) content.style.display = 'none';
      if (errBox) { errBox.style.display = 'none'; errBox.textContent = ''; }
      if (resBox) { resBox.style.display = 'none'; resBox.innerHTML = ''; }
      if (phraseEl) phraseEl.value = '';
      if (finalChk) finalChk.checked = false;
      if (bakChk) bakChk.checked = true;
      if (reasonEl) reasonEl.value = '';
      this.syncClearAllConfirmState();

      try {
        const res = await window.ChatApi.getItClearDataPreview();
        if (!res || !res.success || !res.data) {
          if (loading) loading.style.display = 'none';
          if (errBox) { errBox.textContent = res?.message || 'تعذر تحميل ملخص البيانات.'; errBox.style.display = 'block'; }
          return;
        }
        const d = res.data;
        const totalBadge = document.getElementById('it-clear-all-total-badge');
        const filesBadge = document.getElementById('it-clear-all-files-badge');
        const catWrap = document.getElementById('it-clear-all-categories');
        const presWrap = document.getElementById('it-clear-all-preserved');
        const bakNote = document.getElementById('it-clear-all-backup-note');

        if (totalBadge) totalBadge.textContent = `${Number(d.totalRecordsToDelete || 0).toLocaleString('en-US')} سجل تشغيلي`;
        if (filesBadge) filesBadge.textContent = `${Number(d.attachmentsFilesCount || 0).toLocaleString('en-US')} ملف مرفق`;
        if (bakNote) bakNote.textContent = d.backupNoteAr || '';
        if (catWrap) {
          catWrap.innerHTML = (d.categories || []).map(c => `
            <div style="display:flex; justify-content:space-between; align-items:center; gap:8px; background:#F8FAFC; border:1px solid #E2E8F0; border-radius:8px; padding:0.55rem 0.75rem;">
              <div style="min-width:0;">
                <div style="font-size:0.81rem; font-weight:800; color:#0F172A;">${this.escape(c.categoryAr)}</div>
                <div style="font-size:0.71rem; color:#64748B;">${this.escape(c.categoryEn)}</div>
              </div>
              <span class="it-badge ${c.recordCount > 0 ? 'it-badge-suspended' : 'it-badge-inactive'}" style="flex-shrink:0;">${Number(c.recordCount || 0).toLocaleString('en-US')}</span>
            </div>
          `).join('');
        }
        if (presWrap) {
          presWrap.innerHTML = (d.preservedItems || []).map(p => `<li>${this.escape(p)}</li>`).join('');
        }
        if (loading) loading.style.display = 'none';
        if (content) content.style.display = 'block';
        this.syncClearAllConfirmState();
      } catch (err) {
        if (loading) loading.style.display = 'none';
        if (errBox) { errBox.textContent = 'حدث خطأ أثناء الاتصال بالخادم.'; errBox.style.display = 'block'; }
      }
    }

    syncClearAllConfirmState() {
      const phrase = (document.getElementById('it-clear-all-phrase')?.value || '').trim();
      const checked = !!document.getElementById('it-clear-all-final-chk')?.checked;
      const btn = document.getElementById('it-clear-all-confirm-btn');
      if (!btn) return;
      const ready = phrase === 'DELETE ALL DATA' && checked && !this._clearAllBusy;
      btn.disabled = !ready;
      btn.style.opacity = ready ? '1' : '0.55';
    }

    async executeClearAllData() {
      const phrase = (document.getElementById('it-clear-all-phrase')?.value || '').trim();
      const finalConfirmed = !!document.getElementById('it-clear-all-final-chk')?.checked;
      const createBackup = !!document.getElementById('it-clear-all-backup-chk')?.checked;
      const reason = (document.getElementById('it-clear-all-reason')?.value || '').trim();
      const errBox = document.getElementById('it-clear-all-error');
      const resBox = document.getElementById('it-clear-all-result');
      const btn = document.getElementById('it-clear-all-confirm-btn');

      if (phrase !== 'DELETE ALL DATA' || !finalConfirmed || this._clearAllBusy) return;
      this._clearAllBusy = true;
      if (errBox) { errBox.style.display = 'none'; errBox.textContent = ''; }
      if (btn) { btn.disabled = true; btn.style.opacity = '0.7'; btn.textContent = '⏳ جاري النسخ الاحتياطي والمسح...'; }

      try {
        const res = await window.ChatApi.clearAllItOperationalData({
          confirmationPhrase: phrase,
          finalConfirmed,
          createBackup,
          reason
        });
        if (!res || !res.success || !res.data) {
          if (errBox) { errBox.textContent = res?.message || 'فشل مسح البيانات.'; errBox.style.display = 'block'; }
          return;
        }
        const d = res.data;
        if (resBox) {
          resBox.style.display = 'block';
          resBox.innerHTML = `
            <div style="font-weight:900; margin-bottom:4px;">✅ ${this.escape(d.message)}</div>
            <div style="font-size:0.8rem;">السجلات المحذوفة: <b>${Number(d.totalRecordsDeleted || 0).toLocaleString('en-US')}</b> • ملفات المرفقات المحذوفة: <b>${d.filesDeletedCount || 0}</b></div>
            ${d.backupCreated && d.backupFileName ? `<div style="margin-top:6px;"><button type="button" class="it-btn-secondary" data-download-backup="${this.escape(d.backupFileName)}" style="padding:4px 10px; font-size:0.78rem;">⬇️ تحميل النسخة الاحتياطية (${this.escape(d.backupFileName)})</button></div>` : ''}
          `;
          resBox.querySelector('button[data-download-backup]')?.addEventListener('click', (e) => {
            this.downloadBackupFile(e.currentTarget.getAttribute('data-download-backup'));
          });
        }
        document.getElementById('it-clear-all-content').style.display = 'none';
        this.notify(d.message, 'success');
        await Promise.all([
          this.loadUsers(),
          this.loadAuditLogs(),
          this.refreshTransactionsCardBadge(),
          this.checkCompanyAttachmentsCard()
        ]);
      } catch (err) {
        if (errBox) { errBox.textContent = 'حدث خطأ أثناء تنفيذ المسح. تم حماية قاعدة البيانات.'; errBox.style.display = 'block'; }
      } finally {
        this._clearAllBusy = false;
        if (btn) btn.textContent = '🗑️ تأكيد مسح جميع البيانات';
        this.syncClearAllConfirmState();
      }
    }

    async openBackupsModal() {
      const modal = document.getElementById('it-backups-modal');
      const body = document.getElementById('it-backups-list-body');
      if (!modal || !body) return;
      modal.style.display = 'flex';
      body.innerHTML = '<div style="text-align:center; padding:1.5rem; color:#64748B;">جاري تحميل النسخ الاحتياطية...</div>';
      try {
        const res = await window.ChatApi.getItDataBackups();
        const items = (res && res.success && Array.isArray(res.data)) ? res.data : [];
        if (items.length === 0) {
          body.innerHTML = '<div style="text-align:center; padding:1.75rem; color:#64748B;">لا توجد نسخ احتياطية مسجلة حتى الآن.</div>';
          return;
        }
        body.innerHTML = items.map(b => `
          <div style="display:flex; justify-content:space-between; align-items:center; gap:10px; border:1px solid #E2E8F0; border-radius:9px; padding:0.7rem 0.85rem; margin-bottom:0.55rem; background:#F8FAFC;">
            <div style="min-width:0;">
              <div style="font-family:monospace; font-size:0.8rem; font-weight:800; color:#0F172A; word-break:break-all;">${this.escape(b.fileName)}</div>
              <div style="font-size:0.74rem; color:#64748B; margin-top:2px;">${this.escape(this.formatDateTime(b.createdAtUtc))} • ${this.escape(this.formatFileSize(b.fileSizeBytes))}</div>
            </div>
            <button type="button" class="it-btn-secondary" data-download-backup="${this.escape(b.fileName)}" style="flex-shrink:0; font-size:0.78rem;">⬇️ تحميل</button>
          </div>
        `).join('');
        body.querySelectorAll('button[data-download-backup]').forEach(btn => {
          btn.addEventListener('click', () => this.downloadBackupFile(btn.getAttribute('data-download-backup')));
        });
      } catch {
        body.innerHTML = '<div style="text-align:center; padding:1.5rem; color:#DC2626;">تعذر تحميل قائمة النسخ الاحتياطية.</div>';
      }
    }

    async downloadBackupFile(fileName) {
      if (!fileName) return;
      try {
        const blob = await window.ChatApi.fetchCompanyAttachmentBlob(`/api/it-admin/data/backups/${encodeURIComponent(fileName)}/download`);
        if (!blob) { this.notify('تعذر تحميل النسخة الاحتياطية.', 'error'); return; }
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1500);
      } catch {
        this.notify('حدث خطأ أثناء تحميل ملف النسخة الاحتياطية.', 'error');
      }
    }

    // =========================================================================
    // INDIVIDUAL TRANSACTION DELETION
    // =========================================================================

    async openDeleteTxModal(key) {
      const modal = document.getElementById('it-tx-delete-modal');
      const loading = document.getElementById('it-tx-delete-loading');
      const content = document.getElementById('it-tx-delete-content');
      const errBox = document.getElementById('it-tx-delete-error');
      const blockedBox = document.getElementById('it-tx-delete-blocked');
      const confirmArea = document.getElementById('it-tx-delete-confirm-area');
      const chk = document.getElementById('it-tx-delete-confirm-chk');
      const reasonEl = document.getElementById('it-tx-delete-reason');
      if (!modal) return;

      this._pendingDeleteTxKey = key;
      this._pendingDeleteCanDelete = false;
      modal.style.display = 'flex';
      if (loading) loading.style.display = 'block';
      if (content) content.style.display = 'none';
      if (errBox) { errBox.style.display = 'none'; errBox.textContent = ''; }
      if (blockedBox) { blockedBox.style.display = 'none'; blockedBox.textContent = ''; }
      if (chk) chk.checked = false;
      if (reasonEl) reasonEl.value = '';
      this.syncDeleteTxConfirmState();

      try {
        const res = await window.ChatApi.getItTransactionDeletePreview(key);
        if (!res || !res.success || !res.data) {
          if (loading) loading.style.display = 'none';
          if (errBox) { errBox.textContent = res?.message || 'تعذر فحص العملية.'; errBox.style.display = 'block'; }
          return;
        }
        const p = res.data;
        this._pendingDeleteCanDelete = !!p.canDelete;

        const sumEl = document.getElementById('it-tx-delete-summary');
        if (sumEl) {
          sumEl.innerHTML = `
            <div><b>معرف العملية:</b> <span style="font-family:monospace;">${this.escape(p.transactionId)}</span></div>
            <div><b>نوع العملية:</b> ${this.escape(p.transactionTypeAr)}</div>
            <div><b>القسم:</b> ${this.escape(p.departmentAr)} • <b>الموظف:</b> ${this.escape(p.employee || '—')}</div>
            <div><b>الرقم المرجعي:</b> <span style="font-family:monospace;">${this.escape(p.referenceNumber || '—')}</span> • <b>التاريخ:</b> ${this.escape(this.formatDateTime(p.createdAt))}</div>
            <div><b>المرفقات المرتبطة:</b> ${p.attachmentsCount || 0}</div>
          `;
        }

        const affWrap = document.getElementById('it-tx-delete-affected-wrap');
        const affList = document.getElementById('it-tx-delete-affected-list');
        if (affWrap && affList) {
          if (Array.isArray(p.affectedRecords) && p.affectedRecords.length > 0) {
            affWrap.style.display = 'block';
            affList.innerHTML = p.affectedRecords.map(r =>
              `<span class="it-badge it-badge-suspended">${this.escape(r.label)}: ${r.count}</span>`
            ).join('');
          } else {
            affWrap.style.display = 'none';
          }
        }

        const warnBox = document.getElementById('it-tx-delete-warnings');
        if (warnBox) {
          if (Array.isArray(p.warnings) && p.warnings.length > 0) {
            warnBox.style.display = 'block';
            warnBox.innerHTML = p.warnings.map(w => `<div>⚠️ ${this.escape(w)}</div>`).join('');
          } else {
            warnBox.style.display = 'none';
          }
        }

        if (!p.canDelete) {
          if (blockedBox) { blockedBox.textContent = p.blockingReason || 'لا يمكن حذف هذه العملية حالياً لوجود سجلات تابعة.'; blockedBox.style.display = 'block'; }
          if (confirmArea) confirmArea.style.display = 'none';
        } else {
          if (blockedBox) blockedBox.style.display = 'none';
          if (confirmArea) confirmArea.style.display = 'block';
        }

        if (loading) loading.style.display = 'none';
        if (content) content.style.display = 'block';
        this.syncDeleteTxConfirmState();
      } catch {
        if (loading) loading.style.display = 'none';
        if (errBox) { errBox.textContent = 'حدث خطأ أثناء الاتصال بالخادم.'; errBox.style.display = 'block'; }
      }
    }

    syncDeleteTxConfirmState() {
      const chk = !!document.getElementById('it-tx-delete-confirm-chk')?.checked;
      const btn = document.getElementById('it-tx-delete-confirm-btn');
      if (!btn) return;
      const ready = !!this._pendingDeleteCanDelete && chk && !this._deleteTxBusy;
      btn.disabled = !ready;
      btn.style.opacity = ready ? '1' : '0.55';
    }

    async executeDeleteTransaction() {
      const key = this._pendingDeleteTxKey;
      if (!key || !this._pendingDeleteCanDelete || this._deleteTxBusy) return;
      const chk = !!document.getElementById('it-tx-delete-confirm-chk')?.checked;
      if (!chk) return;

      const reason = (document.getElementById('it-tx-delete-reason')?.value || '').trim();
      const errBox = document.getElementById('it-tx-delete-error');
      const btn = document.getElementById('it-tx-delete-confirm-btn');
      this._deleteTxBusy = true;
      if (errBox) { errBox.style.display = 'none'; errBox.textContent = ''; }
      if (btn) { btn.disabled = true; btn.style.opacity = '0.7'; btn.textContent = '⏳ جاري الحذف...'; }

      try {
        const res = await window.ChatApi.deleteItTransaction(key, { confirmed: true, reason });
        if (!res || !res.success) {
          if (errBox) { errBox.textContent = res?.message || 'تعذر حذف العملية.'; errBox.style.display = 'block'; }
          return;
        }
        this.notify(res.message || 'تم حذف العملية بنجاح.', 'success');
        this.closeModal('it-tx-delete-modal');
        if (this.activeTxDetail?.key === key) this.closeTransactionDrawer();
        await Promise.all([
          this.loadTransactions(true),
          this.refreshTransactionsCardBadge(),
          this.loadAuditLogs(),
          this.checkCompanyAttachmentsCard()
        ]);
      } catch {
        if (errBox) { errBox.textContent = 'حدث خطأ أثناء تنفيذ الحذف.'; errBox.style.display = 'block'; }
      } finally {
        this._deleteTxBusy = false;
        if (btn) btn.textContent = '🗑️ حذف العملية نهائياً';
        this.syncDeleteTxConfirmState();
      }
    }

    async showAttachmentsView(pushRoute = true) {
      this.init();
      const accessRes = await window.ChatApi.verifyItAttachmentsAccess();
      if (!accessRes || !accessRes.success || accessRes.status === 403) {
        this.hasAttachmentsAccess = false;
        if (this.attachmentsCard) this.attachmentsCard.style.display = 'none';
        this.notify(accessRes?.message || 'الوصول لمرفقات الشركة مقتصر على حساب Rashad فقط.', 'error');
        await this.showOverviewView(true);
        return;
      }

      this.hasAttachmentsAccess = true;
      this.activeItSubView = 'attachments';
      if (this.overviewView) this.overviewView.style.display = 'none';
      if (this.attachmentsView) this.attachmentsView.style.display = 'block';
      if (pushRoute && window.location.pathname !== '/it-admin/attachments') {
        history.pushState({ view: 'it-admin', subRoute: '/it-admin/attachments' }, '', '/it-admin/attachments');
      }

      this.attPage = 1;
      await this.loadCompanyAttachments(true);
    }

    async checkCompanyAttachmentsCard() {
      if (!this.attachmentsCard) return;
      const u = window.ChatApi?.getCurrentUser();
      const uname = (u?.username || '').trim().toLowerCase();
      if (uname !== 'rashad.it') {
        this.hasAttachmentsAccess = false;
        this.attachmentsCard.style.display = 'none';
        return;
      }

      try {
        const accessRes = await window.ChatApi.verifyItAttachmentsAccess();
        if (!accessRes || !accessRes.success || accessRes.status === 403) {
          this.hasAttachmentsAccess = false;
          this.attachmentsCard.style.display = 'none';
          return;
        }
        this.hasAttachmentsAccess = true;
        this.attachmentsCard.style.display = 'block';

        const countRes = await window.ChatApi.getCompanyAttachments({ page: 1, pageSize: 1 });
        if (countRes && countRes.success && countRes.data && this.attachmentsCardBadge) {
          this.attachmentsCardBadge.textContent = `${countRes.data.overallTotalCount ?? 0} مرفق`;
        }
      } catch {
        this.attachmentsCard.style.display = 'none';
      }
    }

    async loadCompanyAttachments(refreshDropdowns = false) {
      if (!this.attTbody) return;
      this.attTbody.innerHTML = '<tr><td colspan="8" style="text-align:center; padding:2rem; color:#64748B;">جاري البحث واسترجاع المرفقات من كافة الأقسام...</td></tr>';

      try {
        const res = await window.ChatApi.getCompanyAttachments({
          search: this.attSearchInput?.value?.trim() || '',
          department: this.attDeptFilter?.value || 'ALL',
          fileType: this.attFileTypeFilter?.value || 'ALL',
          sourceType: this.attSourceFilter?.value || 'ALL',
          dateFrom: this.attDateFrom?.value || '',
          dateTo: this.attDateTo?.value || '',
          page: this.attPage,
          pageSize: Number(this.attPageSize?.value || 25)
        });

        if (!res || !res.success || !res.data) {
          this.attTbody.innerHTML = `<tr><td colspan="8" style="text-align:center; padding:2rem; color:#DC2626;">${this.escape(res?.message || 'تعذر تحميل مرفقات الشركة.')}</td></tr>`;
          return;
        }

        const data = res.data;
        this.attItems = Array.isArray(data.items) ? data.items : [];
        this.attPage = data.page || 1;
        this.attTotalPages = data.totalPages || 1;

        document.getElementById('it-att-kpi-total').textContent = String(data.totalCount ?? 0);
        document.getElementById('it-att-kpi-overall').textContent = String(data.overallTotalCount ?? 0);
        const ftCounts = data.fileTypeCounts || {};
        document.getElementById('it-att-kpi-pdf').textContent = String(ftCounts.PDF ?? ftCounts.pdf ?? 0);
        document.getElementById('it-att-kpi-images').textContent = String((ftCounts.JPEG ?? ftCounts.jpeg ?? 0) + (ftCounts.JPG ?? ftCounts.jpg ?? 0));

        if (refreshDropdowns || !this.attFiltersLoaded) {
          this.populateAttachmentDropdowns(data.availableDepartments || [], data.availableSourceTypes || []);
          this.attFiltersLoaded = true;
        }

        if (this.attPageInfo) {
          this.attPageInfo.textContent = `صفحة ${this.attPage} من ${this.attTotalPages} (إجمالي النتائج: ${data.totalCount ?? 0})`;
        }
        if (this.attBtnPrev) this.attBtnPrev.disabled = this.attPage <= 1;
        if (this.attBtnNext) this.attBtnNext.disabled = this.attPage >= this.attTotalPages;

        this.renderCompanyAttachmentsTable();
      } catch (err) {
        console.error('[IT Attachments] Error loading attachments:', err);
        this.attTbody.innerHTML = '<tr><td colspan="8" style="text-align:center; padding:2rem; color:#DC2626;">حدث خطأ أثناء الاتصال بالخادم.</td></tr>';
      }
    }

    populateAttachmentDropdowns(departments, sourceTypes) {
      if (this.attDeptFilter) {
        const cur = this.attDeptFilter.value || 'ALL';
        this.attDeptFilter.innerHTML = '<option value="ALL">كل الأقسام</option>' +
          departments.map(d => `<option value="${this.escape(d.value)}">${this.escape(d.labelAr)} (${d.count})</option>`).join('');
        this.attDeptFilter.value = cur;
      }

      if (this.attSourceFilter) {
        const cur = this.attSourceFilter.value || 'ALL';
        this.attSourceFilter.innerHTML = '<option value="ALL">كل مصادر العمليات</option>' +
          sourceTypes.map(s => `<option value="${this.escape(s.value)}">${this.escape(s.labelAr)} (${s.count})</option>`).join('');
        this.attSourceFilter.value = cur;
      }
    }

    renderCompanyAttachmentsTable() {
      if (!this.attTbody) return;
      if (!this.attItems.length) {
        this.attTbody.innerHTML = `
          <tr>
            <td colspan="8" style="text-align:center; padding:2.5rem; color:#64748B;">
              لا توجد مرفقات PDF أو JPEG أو JPG مطابقة لمعايير البحث الحالية.
            </td>
          </tr>
        `;
        return;
      }

      this.attTbody.innerHTML = this.attItems.map(item => {
        const isPdf = item.fileType === 'PDF';
        const typeBadge = isPdf
          ? '<span class="it-badge" style="background:#FEE2E2; color:#991B1B;">PDF</span>'
          : `<span class="it-badge" style="background:#E0F2FE; color:#0369A1;">${this.escape(item.fileType)}</span>`;

        const sizeStr = this.formatFileSize(item.fileSizeBytes);
        const dateStr = this.formatDateOnly(item.uploadedAt);
        const timeStr = this.formatTimeOnly(item.uploadedAt);
        const noteHtml = item.metadataNote
          ? `<div style="font-size:0.72rem; color:#64748B; margin-top:2px;">ℹ️ ${this.escape(item.metadataNote)}</div>`
          : '';
        const sourceOpenBtn = item.sourceRoute
          ? `<button type="button" class="it-action-btn" data-att-action="source" data-att-key="${this.escape(item.key)}" style="margin-top:4px;">فتح القسم</button>`
          : '';
        const missingTag = !item.fileAvailable
          ? '<span class="it-badge it-badge-warn" title="السجل موجود في قاعدة البيانات لكن الملف غير موجود على الخادم">الملف مفقود على الخادم</span>'
          : '';

        return `
          <tr>
            <td>
              <div style="font-weight:800; color:#0F172A; word-break:break-word; max-width:240px;">${this.escape(item.fileName)}</div>
              <div style="font-size:0.75rem; color:#64748B;">${this.escape(sizeStr)}</div>
              ${missingTag}
            </td>
            <td>${typeBadge}</td>
            <td><span class="it-badge" style="background:#EEF2FF; color:#1E40AF;">${this.escape(item.departmentAr)}</span></td>
            <td>
              <div style="font-weight:700; color:#1E293B;">${this.escape(item.sourceTypeAr)}</div>
              <div style="font-size:0.78rem; color:#475569;">${this.escape(item.sourceRecordLabel)}</div>
              ${noteHtml}
              ${sourceOpenBtn}
            </td>
            <td><strong>${this.escape(item.uploadedBy)}</strong></td>
            <td style="white-space:nowrap;">${this.escape(dateStr)}</td>
            <td style="white-space:nowrap;">${this.escape(timeStr)}</td>
            <td>
              <div style="display:flex; gap:6px; flex-wrap:wrap;">
                <button type="button" class="it-action-btn" data-att-action="preview" data-att-key="${this.escape(item.key)}" ${!item.fileAvailable ? 'disabled' : ''} style="background:#EFF6FF; border-color:#93C5FD; color:#1E40AF;">👁️ معاينة</button>
                <button type="button" class="it-action-btn" data-att-action="download" data-att-key="${this.escape(item.key)}" ${!item.fileAvailable ? 'disabled' : ''} style="background:#F0FDF4; border-color:#86EFAC; color:#166534;">⬇️ تحميل</button>
              </div>
            </td>
          </tr>
        `;
      }).join('');
    }

    async openAttachmentPreview(item) {
      this.cleanupPreviewBlob();
      this.activePreviewItem = item;

      const titleEl = document.getElementById('it-att-preview-title');
      const metaEl = document.getElementById('it-att-preview-meta');
      const srcBtn = document.getElementById('it-att-modal-source-btn');

      if (titleEl) titleEl.textContent = item.fileName;
      if (metaEl) {
        metaEl.textContent = `${item.departmentAr} • ${item.sourceRecordLabel} • رُفع بواسطة: ${item.uploadedBy} • ${this.formatDateOnly(item.uploadedAt)} ${this.formatTimeOnly(item.uploadedAt)}`;
      }
      if (srcBtn) {
        srcBtn.style.display = item.sourceRoute ? 'inline-flex' : 'none';
      }

      if (this.attPreviewIframe) {
        this.attPreviewIframe.style.display = 'none';
        this.attPreviewIframe.src = 'about:blank';
      }
      if (this.attPreviewImg) {
        this.attPreviewImg.style.display = 'none';
        this.attPreviewImg.src = '';
      }
      if (this.attPreviewStatus) {
        this.attPreviewStatus.style.display = 'block';
        this.attPreviewStatus.style.color = '#475569';
        this.attPreviewStatus.textContent = 'جاري تحميل المرفق الأصلي للمعاينة...';
      }

      this.openModal('it-att-preview-modal');

      try {
        const blob = await window.ChatApi.fetchCompanyAttachmentBlob(item.previewUrl);
        this.activePreviewBlobUrl = URL.createObjectURL(blob);

        if (this.attPreviewStatus) this.attPreviewStatus.style.display = 'none';

        if (item.fileType === 'PDF') {
          if (this.attPreviewIframe) {
            this.attPreviewIframe.src = this.activePreviewBlobUrl;
            this.attPreviewIframe.style.display = 'block';
          }
        } else if (['JPG', 'JPEG', 'PNG'].includes(String(item.fileType || '').toUpperCase())) {
          if (this.attPreviewImg) {
            this.attPreviewImg.src = this.activePreviewBlobUrl;
            this.attPreviewImg.style.display = 'block';
          }
        } else {
          if (this.attPreviewStatus) {
            this.attPreviewStatus.style.display = 'block';
            this.attPreviewStatus.style.color = '#475569';
            this.attPreviewStatus.textContent = `معاينة صيغة (${item.fileType}) غير مدعومة مباشرة — يمكنك تحميل الملف الأصلي (${item.fileName}).`;
          }
        }
      } catch (err) {
        if (this.attPreviewStatus) {
          this.attPreviewStatus.style.display = 'block';
          this.attPreviewStatus.style.color = '#DC2626';
          this.attPreviewStatus.textContent = err?.message || 'تعذر معاينة الملف.';
        }
      }
    }

    async downloadOriginalAttachment(item) {
      try {
        const blob = await window.ChatApi.fetchCompanyAttachmentBlob(item.downloadUrl);
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = item.fileName || 'attachment';
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 5000);
      } catch (err) {
        this.notify(err?.message || 'تعذر تحميل المرفق.', 'error');
      }
    }

    openSourceRoute(route) {
      if (!route || !window.ChatApp) return;
      const clean = route.toLowerCase();
      if (clean.startsWith('/laboratory')) window.ChatApp.enterDepartment('laboratory', route);
      else if (clean.startsWith('/qoc')) window.ChatApp.enterDepartment('qoc');
      else if (clean.startsWith('/production')) window.ChatApp.enterDepartment('production', route);
      else if (clean.startsWith('/storage')) window.ChatApp.enterDepartment('storage', route);
      else if (clean.startsWith('/transportation')) window.ChatApp.enterDepartment('transportation');
      else if (clean.startsWith('/attendance')) window.ChatApp.enterDepartment('attendance');
      else if (clean.startsWith('/coordination')) window.ChatApp.enterDepartment('coordination');
      else if (clean.startsWith('/finance')) window.ChatApp.enterDepartment('finance', route);
    }

    cleanupPreviewBlob() {
      if (this.activePreviewBlobUrl) {
        URL.revokeObjectURL(this.activePreviewBlobUrl);
        this.activePreviewBlobUrl = null;
      }
    }

    closePreviewModal() {
      this.cleanupPreviewBlob();
      this.activePreviewItem = null;
      if (this.attPreviewIframe) this.attPreviewIframe.src = 'about:blank';
      if (this.attPreviewImg) this.attPreviewImg.src = '';
      this.closeModal('it-att-preview-modal');
    }

    formatFileSize(bytes) {
      const b = Number(bytes || 0);
      if (!b || b <= 0) return '—';
      if (b < 1024) return `${b} B`;
      if (b < 1024 * 1024) return `${(b / 1024).toFixed(1)} KB`;
      return `${(b / (1024 * 1024)).toFixed(2)} MB`;
    }

    formatDateOnly(val) {
      if (!val) return '-';
      try {
        return new Date(val).toLocaleDateString('ar-EG', { year: 'numeric', month: '2-digit', day: '2-digit' });
      } catch {
        return String(val);
      }
    }

    formatTimeOnly(val) {
      if (!val) return '-';
      try {
        return new Date(val).toLocaleTimeString('ar-EG', { hour: '2-digit', minute: '2-digit' });
      } catch {
        return '-';
      }
    }

    async loadMetadata() {
      try {
        const res = await window.ChatApi.getItAccountsMetadata();
        if (res && res.success && res.data) {
          this.metadata = res.data;
          this.roleLabelMap = {};
          (this.metadata.roles || []).forEach(r => {
            this.roleLabelMap[r.value.toUpperCase()] = r.labelAr;
          });
          this.populateSelectOptions();
        }
      } catch (err) {
        console.error('[IT Admin] Failed to load metadata:', err);
      }
    }

    populateSelectOptions() {
      const roles = this.metadata.roles || [];
      const depts = this.metadata.departments || [];

      if (this.roleFilter) {
        const cur = this.roleFilter.value;
        this.roleFilter.innerHTML = `<option value="">كل الصلاحيات (All Roles)</option>` +
          roles.map(r => `<option value="${this.escape(r.value)}">${this.escape(r.labelAr)}</option>`).join('');
        this.roleFilter.value = cur;
      }

      if (this.deptFilter) {
        const cur = this.deptFilter.value;
        this.deptFilter.innerHTML = `<option value="">كل الأقسام (All Departments)</option>` +
          depts.map(d => `<option value="${this.escape(d)}">${this.escape(this.departmentAr(d))}</option>`).join('');
        this.deptFilter.value = cur;
      }

      if (this.accRole) {
        this.accRole.innerHTML = roles.map(r =>
          `<option value="${this.escape(r.value)}">${this.escape(r.labelAr)} — ${this.escape(r.labelEn)}</option>`
        ).join('');
      }

      if (this.accDepartment) {
        this.accDepartment.innerHTML = depts.map(d =>
          `<option value="${this.escape(d)}">${this.escape(this.departmentAr(d))} (${this.escape(d)})</option>`
        ).join('');
      }
    }

    async loadUsers() {
      if (!this.usersTbody) return;
      try {
        const res = await window.ChatApi.getItUsers({
          search: this.searchInput?.value?.trim() || '',
          department: this.deptFilter?.value || '',
          role: this.roleFilter?.value || '',
          status: this.statusFilter?.value || ''
        });

        if (res && res.success && Array.isArray(res.data)) {
          this.users = res.data;
          this.renderUsersTable();
          this.updateKpis();
        } else {
          this.usersTbody.innerHTML = `<tr><td colspan="7" style="text-align:center; padding:1.5rem; color:#DC2626;">${this.escape(res?.message || 'تعذر تحميل حسابات الموظفين.')}</td></tr>`;
        }
      } catch (err) {
        console.error('[IT Admin] Error loading users:', err);
        this.usersTbody.innerHTML = `<tr><td colspan="7" style="text-align:center; padding:1.5rem; color:#DC2626;">حدث خطأ أثناء الاتصال بالخادم.</td></tr>`;
      }
    }

    updateKpis() {
      const total = this.users.length;
      const active = this.users.filter(u => u.isActive && !u.isSuspended).length;
      const suspended = this.users.filter(u => u.isSuspended || !u.isActive).length;
      const pendingPwd = this.users.filter(u => u.mustChangePassword).length;

      if (this.kpiTotal) this.kpiTotal.textContent = total;
      if (this.kpiActive) this.kpiActive.textContent = active;
      if (this.kpiSuspended) this.kpiSuspended.textContent = suspended;
      if (this.kpiPendingPwd) this.kpiPendingPwd.textContent = pendingPwd;
    }

    renderUsersTable() {
      if (!this.usersTbody) return;
      if (!this.users.length) {
        this.usersTbody.innerHTML = `<tr><td colspan="7" style="text-align:center; padding:2rem; color:#64748B;">لا توجد حسابات مطابقة لمعايير البحث والتصفية الحالية.</td></tr>`;
        return;
      }

      const currentUser = window.ChatApi?.getCurrentUser();
      const myId = currentUser?.id;

      this.usersTbody.innerHTML = this.users.map(u => {
        const roleAr = this.roleLabelMap[(u.role || '').toUpperCase()] || u.role;
        const deptAr = this.departmentAr(u.department);
        const isSuspended = !!u.isSuspended || (u.status || '').toLowerCase() === 'suspended';
        const isInactive = !u.isActive && !isSuspended;

        let statusBadge = `<span class="it-badge it-badge-active">نشط</span>`;
        if (isSuspended) {
          statusBadge = `<span class="it-badge it-badge-suspended" title="${this.escape(u.suspensionReason || '')}">موقوف / محظور</span>`;
        } else if (isInactive) {
          statusBadge = `<span class="it-badge it-badge-inactive">غير مفعل</span>`;
        }

        const pwdBadge = u.mustChangePassword
          ? `<div style="margin-top:4px;"><span class="it-badge it-badge-warn">يتطلب تغيير كلمة المرور</span></div>`
          : '';

        const lastLoginTxt = u.lastLoginAt ? this.formatDateTime(u.lastLoginAt) : 'لم يسجل دخول بعد';
        const isMe = myId && u.id === myId;

        return `
          <tr>
            <td>
              <div style="font-weight:800; color:#0F172A;">${this.escape(u.fullName)} ${isMe ? '<span style="font-size:0.7rem; color:#2563EB;">(أنت)</span>' : ''}</div>
              <div style="font-size:0.78rem; color:#64748B;">${this.escape(u.email)}</div>
            </td>
            <td>
              <span style="font-family:monospace; font-weight:700; color:#1E293B; background:#F1F5F9; padding:2px 8px; border-radius:6px;">${this.escape(u.username)}</span>
              <div style="font-size:0.76rem; color:#64748B; margin-top:3px;">${this.escape(u.phoneNumber || '-')}</div>
            </td>
            <td>
              <div style="font-weight:700; color:#1E40AF;">${this.escape(roleAr)}</div>
              <div style="font-size:0.74rem; color:#64748B; font-family:monospace;">${this.escape(u.role)}</div>
            </td>
            <td><strong>${this.escape(deptAr)}</strong></td>
            <td>${statusBadge}${pwdBadge}</td>
            <td style="font-size:0.8rem; color:#475569;">${lastLoginTxt}</td>
            <td>
              <div style="display:flex; gap:6px; flex-wrap:wrap;">
                <button type="button" class="it-action-btn it-btn-edit" data-action="edit" data-id="${u.id}">✏️ تعديل</button>
                <button type="button" class="it-action-btn it-btn-pwd" data-action="reset-pwd" data-id="${u.id}">🔑 كلمة المرور</button>
                ${(isSuspended || isInactive)
                  ? `<button type="button" class="it-action-btn it-btn-activate" data-action="activate" data-id="${u.id}">✅ تفعيل</button>`
                  : `<button type="button" class="it-action-btn it-btn-suspend" data-action="suspend" data-id="${u.id}" ${isMe ? 'disabled title="لا يمكنك تعليق حسابك الشخصي"' : ''}>⛔ حظر</button>`
                }
                <button type="button" class="it-action-btn it-btn-delete" data-action="delete" data-id="${u.id}" ${isMe ? 'disabled title="لا يمكنك حذف حسابك الشخصي"' : ''}>🗑️ حذف</button>
              </div>
            </td>
          </tr>
        `;
      }).join('');

      this.usersTbody.querySelectorAll('button[data-action]').forEach(btn => {
        btn.addEventListener('click', () => {
          const action = btn.getAttribute('data-action');
          const id = btn.getAttribute('data-id');
          const user = this.users.find(x => x.id === id);
          if (!user) return;

          if (action === 'edit') this.openEditModal(user);
          else if (action === 'reset-pwd') this.openResetPasswordModal(user);
          else if (action === 'suspend') this.openSuspendModal(user);
          else if (action === 'activate') this.handleActivateUser(user);
          else if (action === 'delete') this.openDeleteModal(user);
        });
      });
    }

    async loadAuditLogs() {
      if (!this.auditTbody) return;
      try {
        const res = await window.ChatApi.getItAuditLogs(30);
        if (res && res.success && Array.isArray(res.data)) {
          this.auditLogs = res.data;
          if (!this.auditLogs.length) {
            this.auditTbody.innerHTML = `<tr><td colspan="5" style="text-align:center; padding:1.25rem; color:#64748B;">لا توجد سجلات حتى الآن.</td></tr>`;
            return;
          }
          this.auditTbody.innerHTML = this.auditLogs.map(log => `
            <tr>
              <td style="font-size:0.78rem; color:#475569; white-space:nowrap;">${this.formatDateTime(log.timestamp)}</td>
              <td><strong>${this.escape(log.actorName || log.actorUsername)}</strong></td>
              <td><span class="it-badge it-badge-audit">${this.escape(log.action)}</span></td>
              <td><strong>${this.escape(log.targetName || log.targetUsername)}</strong></td>
              <td style="font-size:0.8rem; color:#334155;">${this.escape(log.details || '-')}</td>
            </tr>
          `).join('');
        }
      } catch (err) {
        console.error('[IT Admin] Error loading audit logs:', err);
      }
    }

    openCreateModal() {
      this.activeUserForAction = null;
      if (this.accountModalTitle) this.accountModalTitle.textContent = 'إنشاء حساب موظف جديد';
      if (this.accIdInput) this.accIdInput.value = '';
      if (this.accFullName) this.accFullName.value = '';
      if (this.accUsername) this.accUsername.value = '';
      if (this.accEmail) this.accEmail.value = '';
      if (this.accPhone) this.accPhone.value = '+20 ';
      if (this.accRole && this.accRole.options.length > 0) {
        this.accRole.selectedIndex = 0;
        this.accRole.dispatchEvent(new Event('change'));
      }
      if (this.accPasswordGroup) this.accPasswordGroup.style.display = 'block';
      if (this.accMustChangeGroup) this.accMustChangeGroup.style.display = 'flex';
      if (this.accPassword) {
        this.accPassword.type = 'password';
        this.accPassword.value = '';
        this.accPassword.required = true;
      }
      if (this.accMustChange) this.accMustChange.checked = true;
      this.openModal('it-account-modal');
    }

    openEditModal(user) {
      this.activeUserForAction = user;
      if (this.accountModalTitle) this.accountModalTitle.textContent = `تعديل حساب: ${user.fullName}`;
      if (this.accIdInput) this.accIdInput.value = user.id;
      if (this.accFullName) this.accFullName.value = user.fullName || '';
      if (this.accUsername) this.accUsername.value = user.username || '';
      if (this.accEmail) this.accEmail.value = user.email || '';
      if (this.accPhone) this.accPhone.value = user.phoneNumber || '';
      if (this.accRole) this.accRole.value = user.role || 'Employee';
      if (this.accDepartment) this.accDepartment.value = user.department || 'General';
      if (this.accPasswordGroup) this.accPasswordGroup.style.display = 'none';
      if (this.accMustChangeGroup) this.accMustChangeGroup.style.display = 'none';
      if (this.accPassword) {
        this.accPassword.required = false;
        this.accPassword.value = '';
      }
      this.openModal('it-account-modal');
    }

    async handleSaveAccount() {
      const id = this.accIdInput?.value;
      const payload = {
        fullName: this.accFullName?.value?.trim() || '',
        username: this.accUsername?.value?.trim() || '',
        email: this.accEmail?.value?.trim() || '',
        phoneNumber: this.accPhone?.value?.trim() || '',
        countryCode: '+20',
        role: this.accRole?.value || 'Employee',
        department: this.accDepartment?.value || ''
      };

      if (!payload.fullName || !payload.username || !payload.email) {
        this.notify('يرجى إدخال الاسم الكامل واسم المستخدم والبريد الإلكتروني.', 'error');
        return;
      }

      if (!id) {
        const pwd = this.accPassword?.value || '';
        if (pwd.length < 8) {
          this.notify('يجب أن تتكون كلمة المرور من 8 أحرف على الأقل.', 'error');
          return;
        }
        payload.password = pwd;
        payload.mustChangePassword = !!this.accMustChange?.checked;

        const res = await window.ChatApi.createItUser(payload);
        if (res && res.success) {
          this.notify('تم إنشاء حساب الموظف في قاعدة البيانات بنجاح.', 'success');
          this.closeModal('it-account-modal');
          await this.loadData();
        } else {
          this.notify(res?.message || 'فشل إنشاء الحساب.', 'error');
        }
      } else {
        const res = await window.ChatApi.updateItUser(id, payload);
        if (res && res.success) {
          this.notify('تم تحديث بيانات الموظف وصلاحياته بنجاح.', 'success');
          this.closeModal('it-account-modal');
          await this.loadData();
        } else {
          this.notify(res?.message || 'فشل تحديث بيانات الحساب.', 'error');
        }
      }
    }

    openResetPasswordModal(user) {
      this.activeUserForAction = user;
      if (this.resetPwdTargetInfo) {
        this.resetPwdTargetInfo.textContent = `${user.fullName} (@${user.username})`;
      }
      if (this.resetPwdInput) {
        this.resetPwdInput.type = 'password';
        this.resetPwdInput.value = '';
      }
      if (this.resetPwdConfirm) {
        this.resetPwdConfirm.type = 'password';
        this.resetPwdConfirm.value = '';
      }
      if (this.resetPwdRequireChange) this.resetPwdRequireChange.checked = true;
      this.openModal('it-reset-pwd-modal');
    }

    async handleResetPasswordSubmit() {
      const user = this.activeUserForAction;
      if (!user) return;

      const pwd = this.resetPwdInput?.value || '';
      const conf = this.resetPwdConfirm?.value || '';
      if (pwd.length < 8) {
        this.notify('يجب أن لا تقل كلمة المرور الجديدة عن 8 أحرف.', 'error');
        return;
      }
      if (pwd !== conf) {
        this.notify('كلمة المرور وتأكيدها غير متطابقين.', 'error');
        return;
      }

      const res = await window.ChatApi.resetItUserPassword(user.id, pwd, !!this.resetPwdRequireChange?.checked);
      if (res && res.success) {
        this.notify(`تم إعادة ضبط كلمة المرور لحساب ${user.username} بنجاح.`, 'success');
        this.closeModal('it-reset-pwd-modal');
        await this.loadData();
      } else {
        this.notify(res?.message || 'تعذر إعادة ضبط كلمة المرور.', 'error');
      }
    }

    openSuspendModal(user) {
      this.activeUserForAction = user;
      if (this.suspendTargetInfo) {
        this.suspendTargetInfo.textContent = `${user.fullName} (@${user.username})`;
      }
      if (this.suspendReason) this.suspendReason.value = '';
      this.openModal('it-suspend-modal');
    }

    async handleSuspendSubmit() {
      const user = this.activeUserForAction;
      if (!user) return;
      const reason = this.suspendReason?.value?.trim() || '';
      const res = await window.ChatApi.suspendItUser(user.id, reason);
      if (res && res.success) {
        this.notify(`تم تعليق / حظر الحساب ${user.username} فوراً.`, 'success');
        this.closeModal('it-suspend-modal');
        await this.loadData();
      } else {
        this.notify(res?.message || 'فشل تعليق الحساب.', 'error');
      }
    }

    async handleActivateUser(user) {
      const res = await window.ChatApi.activateItUser(user.id);
      if (res && res.success) {
        this.notify(`تم إعادة تفعيل الحساب ${user.username} بنجاح.`, 'success');
        await this.loadData();
      } else {
        this.notify(res?.message || 'تعذر تفعيل الحساب.', 'error');
      }
    }

    openDeleteModal(user) {
      this.activeUserForAction = user;
      if (this.deleteTargetInfo) {
        this.deleteTargetInfo.textContent = `${user.fullName} (@${user.username}) — ${user.email}`;
      }
      this.openModal('it-delete-modal');
    }

    async handleDeleteConfirmed() {
      const user = this.activeUserForAction;
      if (!user) return;
      const res = await window.ChatApi.deleteItUser(user.id);
      if (res && res.success) {
        this.notify(`تم حذف الحساب ${user.username} مع الحفاظ على جميع السجلات التاريخية.`, 'success');
        this.closeModal('it-delete-modal');
        await this.loadData();
      } else {
        this.notify(res?.message || 'تعذر حذف الحساب.', 'error');
      }
    }

    generateMemorablePassword() {
      const array = new Uint32Array(1);
      window.crypto.getRandomValues(array);
      const digits = (array[0] % 9000) + 1000;
      const tags = ['Stone', 'Core', 'Site', 'Gate', 'Peak', 'Grid'];
      const tag = tags[array[0] % tags.length];
      return `Fs#${tag}${digits}!`;
    }

    departmentAr(dept) {
      const map = {
        'Management': 'الإدارة العليا والعامة',
        'IT / Admin': 'تقنية المعلومات والإدارة',
        'Transportation & Logistics': 'النقل واللوجستيات',
        'Warehouse': 'المستودعات والمخازن',
        'QOC': 'ضبط الجودة (QOC)',
        'Laboratory': 'المعمل (اختبارات المنتج النهائي)',
        'Production': 'الإنتاج والتشغيل',
        'Finance': 'المالية والمحاسبة',
        'Attendance': 'الحضور والانصراف',
        'Coordination': 'التنسيق والمتابعة',
        'Control & Monitoring': 'التحكم والمراقبة',
        'General': 'عام'
      };
      return map[dept] || dept || 'عام';
    }

    openModal(id) {
      const el = document.getElementById(id);
      if (el) el.style.display = 'flex';
    }

    closeModal(id) {
      const el = document.getElementById(id);
      if (el) el.style.display = 'none';
    }

    notify(message, type = 'info') {
      if (window.ChatApp && typeof window.ChatApp.showToast === 'function') {
        window.ChatApp.showToast(message, type);
      } else {
        alert(message);
      }
    }

    formatDateTime(val) {
      if (!val) return '-';
      try {
        const d = new Date(val);
        return d.toLocaleString('ar-EG', {
          year: 'numeric', month: '2-digit', day: '2-digit',
          hour: '2-digit', minute: '2-digit'
        });
      } catch {
        return String(val);
      }
    }

    escape(str) {
      if (str === null || str === undefined) return '';
      return String(str)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
    }
  }

  window.ItAdminApp = new ItAccountManagementApp();
})();
