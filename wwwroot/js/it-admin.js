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
        this.checkCompanyAttachmentsCard()
      ]);
    }

    async handleRoute(subRoute) {
      this.init();
      const route = (subRoute || window.location.pathname || '/it-admin').toLowerCase();
      if (route.includes('/it-admin/attachments')) {
        await this.showAttachmentsView(false);
      } else {
        await this.showOverviewView(false);
      }
    }

    async showOverviewView(pushRoute = true) {
      this.activeItSubView = 'overview';
      if (this.overviewView) this.overviewView.style.display = 'block';
      if (this.attachmentsView) this.attachmentsView.style.display = 'none';
      if (pushRoute && window.location.pathname !== '/it-admin') {
        history.pushState({ view: 'it-admin', subRoute: '/it-admin' }, '', '/it-admin');
      }
      await this.loadData();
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
        } else {
          if (this.attPreviewImg) {
            this.attPreviewImg.src = this.activePreviewBlobUrl;
            this.attPreviewImg.style.display = 'block';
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
