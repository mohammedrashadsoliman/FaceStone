/* ==========================================================================
   FACESTONE QOC EMPLOYEE DEPARTMENT CONTROLLER (موظف ضبط الجودة)
   Incoming Raw-Material Inspection, Supplier Selection (S, A, M, AL),
   Automatic Supplier-Prefixed Batch Numbers, 3 Mandatory Quality Tests
   (Smoothness / Moisture / Colour). NO weighing or weighbridge fields here.
   ========================================================================== */

(function () {
  'use strict';

  const MANDATORY_TESTS = [
    { testType: 'SMOOTHNESS', nameAr: 'النعومة', nameEn: 'Smoothness' },
    { testType: 'MOISTURE', nameAr: 'الرطوبة', nameEn: 'Moisture' },
    { testType: 'COLOUR', nameAr: 'اللون', nameEn: 'Colour' }
  ];

  class QocApp {
    static init() {
      this.root = document.getElementById('qoc-page-root');
      if (!this.root) return;

      this.suppliers = [];
      this.materials = [];
      this.shipments = [];
      this.activeShipment = null;
      this.activeTab = 'workspace';
      this._lastLocalMutationAt = 0;
      this._toastTimer = null;

      this.bindElements();
      this.ensureToastContainer();
      if (!this.eventsBound) {
        this.bindEvents();
        this.eventsBound = true;
      }

      this.updateUserBadge();
      this.loadAllData();
    }

    static bindElements() {
      this.tabWorkspace = document.getElementById('qoc-tab-workspace');
      this.tabHistory = document.getElementById('qoc-tab-history');
      this.panelWorkspace = document.getElementById('qoc-panel-workspace');
      this.panelHistory = document.getElementById('qoc-panel-history');

      this.alertBox = document.getElementById('qoc-alert-box');
      this.kpiContainer = document.getElementById('qoc-kpi-grid');

      // New Shipment form
      this.supplierSelect = document.getElementById('qoc-supplier-select');
      this.supplierCodeDisplay = document.getElementById('qoc-supplier-code-display');
      this.supplierSeqPreview = document.getElementById('qoc-supplier-seq-preview');
      this.shipmentRefPreview = document.getElementById('qoc-shipment-ref-preview');
      this.materialDropdown = document.getElementById('qoc-material-dropdown');
      this.materialIdInput = document.getElementById('qoc-material-id');
      this.materialTrigger = document.getElementById('qoc-material-trigger');
      this.materialSelectedLabel = document.getElementById('qoc-material-selected-label');
      this.materialSearchInput = document.getElementById('qoc-material-search');
      this.materialOptionsContainer = document.getElementById('qoc-material-options');
      this.regDateInput = document.getElementById('qoc-reg-date');
      this.shipmentNotesInput = document.getElementById('qoc-shipment-notes');
      this.btnCreateShipment = document.getElementById('qoc-btn-create-shipment');

      // Active shipments list & workspace
      this.activeListContainer = document.getElementById('qoc-active-shipments-list');
      this.workspaceContainer = document.getElementById('qoc-shipment-workspace');

      // History filters
      this.histSearch = document.getElementById('qoc-hist-search');
      this.histSupplier = document.getElementById('qoc-hist-supplier');
      this.histStatus = document.getElementById('qoc-hist-status');
      this.histImportStatus = document.getElementById('qoc-hist-import-status');
      this.histRefreshBtn = document.getElementById('qoc-hist-refresh-btn');
      this.histTbody = document.getElementById('qoc-history-tbody');

      // Review / Detail modal
      this.modalBackdrop = document.getElementById('qoc-modal-backdrop');
      this.modalTitle = document.getElementById('qoc-modal-title');
      this.modalBody = document.getElementById('qoc-modal-body');
      this.modalFoot = document.getElementById('qoc-modal-foot');
      this.modalCloseBtn = document.getElementById('qoc-modal-close-btn');
    }

    static bindEvents() {
      this.tabWorkspace?.addEventListener('click', () => this.switchTab('workspace'));
      this.tabHistory?.addEventListener('click', () => this.switchTab('history'));

      this.supplierSelect?.addEventListener('change', () => this.onSupplierSelected());
      this.btnCreateShipment?.addEventListener('click', () => this.handleCreateShipment());

      // Searchable Material dropdown events
      this.materialTrigger?.addEventListener('click', (e) => {
        e.stopPropagation();
        this.toggleMaterialDropdown();
      });
      this.materialSearchInput?.addEventListener('input', () => {
        this.renderMaterialOptions(this.materialSearchInput.value);
      });
      this.materialSearchInput?.addEventListener('click', (e) => e.stopPropagation());
      document.addEventListener('click', (e) => {
        if (this.materialDropdown && !this.materialDropdown.contains(e.target)) {
          this.closeMaterialDropdown();
        }
      });
      document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape') {
          this.closeMaterialDropdown();
          if (this.modalBackdrop?.style.display === 'flex') this.closeModal();
        }
      });

      this.histSearch?.addEventListener('input', this.debounce(() => this.loadHistory(), 250));
      this.histSupplier?.addEventListener('change', () => this.loadHistory());
      this.histStatus?.addEventListener('change', () => this.loadHistory());
      this.histImportStatus?.addEventListener('change', () => this.loadHistory());
      this.histRefreshBtn?.addEventListener('click', () => this.loadAllData());

      this.modalCloseBtn?.addEventListener('click', () => this.closeModal());
      this.modalBackdrop?.addEventListener('click', (e) => {
        if (e.target === this.modalBackdrop) this.closeModal();
      });

      window.addEventListener('facestone:qoc-shipment-changed', (ev) => {
        if (!this.root || this.root.style.display === 'none') return;
        // Avoid redundant workspace re-renders triggered by SignalR echo of our own just-completed action
        if (Date.now() - (this._lastLocalMutationAt || 0) < 2500) {
          this.loadStats();
          return;
        }
        const changedShipmentId = ev?.detail?.shipmentId || ev?.detail?.id;
        if (this.activeShipment && changedShipmentId && changedShipmentId !== this.activeShipment.id) {
          this.loadStats();
          this.loadShipmentsListOnly();
          return;
        }
        this.loadStats();
        this.loadShipmentsListOnly();
      });
    }

    static updateUserBadge(userParam) {
      const user = userParam || (window.ChatApi ? window.ChatApi.getCurrentUser() : null);
      if (!user) return;
      const initials = (user.fullName || user.username || 'QC')
        .split(' ').map(w => w[0]).slice(0, 2).join('').toUpperCase();
      const avatarEl = document.getElementById('qoc-user-avatar');
      const nameEl = document.getElementById('qoc-user-name');
      const roleEl = document.getElementById('qoc-user-role');
      if (avatarEl) avatarEl.textContent = initials;
      if (nameEl) nameEl.textContent = user.fullName || user.username;
      if (roleEl) roleEl.textContent = this.formatRoleAr(user.role);
    }

    static formatRoleAr(role) {
      const r = (role || '').toUpperCase();
      if (r === 'QOC_EMPLOYEE' || r === 'QOC EMPLOYEE') return 'موظف ضبط الجودة';
      if (r === 'CEO') return 'المدير التنفيذي';
      if (r === 'IT') return 'مسؤول النظام (IT)';
      return role || 'موظف ضبط الجودة';
    }

    static switchTab(tab) {
      this.activeTab = tab;
      this.tabWorkspace?.classList.toggle('active', tab === 'workspace');
      this.tabHistory?.classList.toggle('active', tab === 'history');
      if (this.panelWorkspace) this.panelWorkspace.style.display = tab === 'workspace' ? 'block' : 'none';
      if (this.panelHistory) this.panelHistory.style.display = tab === 'history' ? 'block' : 'none';
      if (tab === 'history') this.loadHistory();
    }

    static ensureToastContainer() {
      if (this.toastContainer && document.body.contains(this.toastContainer)) return this.toastContainer;
      let el = document.getElementById('qoc-toast-container');
      if (!el) {
        el = document.createElement('div');
        el.id = 'qoc-toast-container';
        el.className = 'qoc-toast-container';
        document.body.appendChild(el);
      }
      this.toastContainer = el;
      return el;
    }

    static showAlert(type, message) {
      // Non-disruptive floating toast: NEVER calls scrollIntoView so the page stays at its exact scroll position.
      const container = this.ensureToastContainer();
      const cls = type === 'success' ? 'qoc-toast-success' : (type === 'warning' ? 'qoc-toast-warning' : 'qoc-toast-error');
      const toast = document.createElement('div');
      toast.className = `qoc-toast ${cls}`;
      toast.setAttribute('role', type === 'error' ? 'alert' : 'status');
      toast.innerHTML = `<span>${this.esc(message)}</span><button type="button" class="qoc-toast-close" aria-label="إغلاق">×</button>`;
      const dismiss = () => { if (toast.parentNode) toast.parentNode.removeChild(toast); };
      toast.addEventListener('click', dismiss);
      container.innerHTML = '';
      container.appendChild(toast);
      if (this._toastTimer) clearTimeout(this._toastTimer);
      this._toastTimer = setTimeout(dismiss, type === 'error' ? 6000 : 3500);
    }

    static clearAlert() {
      if (this.alertBox) this.alertBox.innerHTML = '';
    }

    static async loadShipmentsListOnly() {
      try {
        const res = await window.ChatApi.getQocShipments();
        if (res && res.success && Array.isArray(res.data)) {
          this.shipments = res.data;
          this.renderActiveShipmentsStrip();
          if (this.activeTab === 'history') this.renderHistoryTable(this.shipments);
        }
      } catch (err) {
        console.warn('Could not refresh QOC shipments strip:', err);
      }
    }

    static async loadAllData() {
      if (this.regDateInput && !this.regDateInput.value) {
        const now = new Date();
        const pad = n => String(n).padStart(2, '0');
        this.regDateInput.value = `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}T${pad(now.getHours())}:${pad(now.getMinutes())}`;
      }

      await Promise.all([
        this.loadSuppliers(),
        this.loadMaterials(),
        this.loadStats(),
        this.loadShipments()
      ]);
      await this.refreshSequencePreview();
    }

    static async loadSuppliers() {
      try {
        const res = await window.ChatApi.getQocSuppliers();
        if (res && res.success && Array.isArray(res.data)) {
          this.suppliers = res.data;
          this.renderSupplierOptions();
        }
      } catch (err) {
        this.showAlert('error', 'تعذر تحميل قائمة الموردين: ' + (err.message || ''));
      }
    }

    static renderSupplierOptions() {
      if (this.supplierSelect) {
        const currentVal = this.supplierSelect.value;
        this.supplierSelect.innerHTML =
          '<option value="">-- اختر المورد --</option>' +
          this.suppliers.map(s => `<option value="${s.id}" data-code="${this.esc(s.code)}" data-name="${this.esc(s.nameAr)}">${this.esc(s.nameAr)}</option>`).join('');
        if (currentVal) this.supplierSelect.value = currentVal;
        this.onSupplierSelected();
      }

      if (this.histSupplier) {
        const prev = this.histSupplier.value || 'ALL';
        this.histSupplier.innerHTML =
          '<option value="ALL">كل الموردين</option>' +
          this.suppliers.map(s => `<option value="${this.esc(s.code)}">${this.esc(s.nameAr)} (${this.esc(s.code)})</option>`).join('');
        this.histSupplier.value = prev;
      }
    }

    static onSupplierSelected() {
      const opt = this.supplierSelect?.options?.[this.supplierSelect.selectedIndex];
      const code = opt ? opt.getAttribute('data-code') : '';
      if (this.supplierCodeDisplay) {
        this.supplierCodeDisplay.textContent = code || '—';
      }
      this.refreshSequencePreview();
    }

    static async refreshSequencePreview() {
      const supplierId = parseInt(this.supplierSelect?.value || '', 10) || null;
      try {
        const res = await window.ChatApi.getQocNextSequencePreview(supplierId);
        if (res && res.success && res.data) {
          if (this.shipmentRefPreview) {
            this.shipmentRefPreview.textContent = res.data.nextShipmentReference || 'QOC-____';
          }
          if (this.supplierSeqPreview) {
            this.supplierSeqPreview.textContent = res.data.nextSupplierShipmentSequence || '—';
          }
        }
      } catch (err) {
        console.warn('Could not load QOC sequence preview:', err);
      }
    }

    static async loadMaterials() {
      try {
        const res = await window.ChatApi.getQocMaterials();
        if (res && res.success && Array.isArray(res.data)) {
          this.materials = res.data;
          this.renderMaterialOptions('');
        }
      } catch (err) {
        console.warn('Could not load raw materials for QOC:', err);
      }
    }

    static toggleMaterialDropdown() {
      if (!this.materialDropdown) return;
      const isOpen = this.materialDropdown.classList.toggle('open');
      this.materialTrigger?.setAttribute('aria-expanded', isOpen ? 'true' : 'false');
      if (isOpen) {
        this.renderMaterialOptions(this.materialSearchInput?.value || '');
        setTimeout(() => this.materialSearchInput?.focus(), 20);
      }
    }

    static closeMaterialDropdown() {
      this.materialDropdown?.classList.remove('open');
      this.materialTrigger?.setAttribute('aria-expanded', 'false');
    }

    static renderMaterialOptions(query) {
      if (!this.materialOptionsContainer) return;
      const q = String(query || '').trim().toLowerCase();
      const selectedId = String(this.materialIdInput?.value || '');
      const filtered = (this.materials || []).filter(m =>
        !q ||
        (m.name && m.name.toLowerCase().includes(q)) ||
        (m.materialTypeAr && m.materialTypeAr.toLowerCase().includes(q))
      );

      if (filtered.length === 0) {
        this.materialOptionsContainer.innerHTML = '<div style="padding:10px; text-align:center; color:#64748B; font-size:0.82rem;">لا توجد مواد مطابقة للبحث</div>';
        return;
      }

      this.materialOptionsContainer.innerHTML = filtered.map(m => {
        const isSel = String(m.id) === selectedId;
        return `
          <button type="button" class="qoc-searchable-option ${isSel ? 'is-selected' : ''}" data-mat-id="${m.id}" data-mat-name="${this.esc(m.name)}" data-mat-type="${this.esc(m.materialTypeAr)}" role="option" aria-selected="${isSel ? 'true' : 'false'}">
            <span>${this.esc(m.name)}</span>
            <span class="qoc-badge qoc-badge-neutral" style="font-size:0.68rem;">${this.esc(m.materialTypeAr)}</span>
          </button>
        `;
      }).join('');

      this.materialOptionsContainer.querySelectorAll('.qoc-searchable-option').forEach(btn => {
        btn.addEventListener('click', (e) => {
          e.stopPropagation();
          const mId = btn.getAttribute('data-mat-id');
          const mName = btn.getAttribute('data-mat-name');
          const mType = btn.getAttribute('data-mat-type');
          if (this.materialIdInput) this.materialIdInput.value = mId;
          if (this.materialSelectedLabel) {
            this.materialSelectedLabel.textContent = `${mName} (${mType})`;
            this.materialSelectedLabel.style.color = '#0F2A5C';
          }
          if (this.materialSearchInput) this.materialSearchInput.value = '';
          this.closeMaterialDropdown();
        });
      });
    }

    static clearSelectedMaterial() {
      if (this.materialIdInput) this.materialIdInput.value = '';
      if (this.materialSelectedLabel) {
        this.materialSelectedLabel.textContent = '-- ابحث واختر نوع المادة --';
        this.materialSelectedLabel.style.color = '#64748B';
      }
      if (this.materialSearchInput) this.materialSearchInput.value = '';
    }

    static async loadStats() {
      if (!this.kpiContainer) return;
      try {
        const res = await window.ChatApi.getQocStats();
        if (res && res.success && res.data) {
          const d = res.data;
          this.kpiContainer.innerHTML = `
            <div class="qoc-kpi-card">
              <div class="qoc-kpi-label">إجمالي الشحنات</div>
              <div class="qoc-kpi-value">${d.totalShipments}</div>
            </div>
            <div class="qoc-kpi-card is-pending">
              <div class="qoc-kpi-label">شحنات قيد الفحص</div>
              <div class="qoc-kpi-value">${d.awaitingInspectionShipments + d.inProgressShipments}</div>
            </div>
            <div class="qoc-kpi-card">
              <div class="qoc-kpi-label">شحنات مكتملة</div>
              <div class="qoc-kpi-value">${d.completedShipments}</div>
            </div>
            <div class="qoc-kpi-card is-accepted">
              <div class="qoc-kpi-label">دفعات مقبولة</div>
              <div class="qoc-kpi-value">${d.acceptedBatches}</div>
            </div>
            <div class="qoc-kpi-card is-rejected">
              <div class="qoc-kpi-label">دفعات مرفوضة</div>
              <div class="qoc-kpi-value">${d.rejectedBatches}</div>
            </div>
            <div class="qoc-kpi-card is-pending">
              <div class="qoc-kpi-label">دفعات معلقة</div>
              <div class="qoc-kpi-value">${d.pendingBatches}</div>
            </div>
          `;
        }
      } catch (err) {
        console.warn('Failed to load QOC stats:', err);
      }
    }

    static async loadShipments(selectId = null) {
      try {
        const res = await window.ChatApi.getQocShipments();
        if (res && res.success && Array.isArray(res.data)) {
          this.shipments = res.data;
          this.renderActiveShipmentsStrip();

          const targetId = selectId ?? this.activeShipment?.id;
          if (targetId) {
            const match = this.shipments.find(s => s.id === targetId);
            this.activeShipment = match || null;
          }
          if (this.activeShipment) {
            this.renderShipmentWorkspace();
          } else {
            const firstActive = this.shipments.find(s => s.inspectionStatus !== 'COMPLETED');
            if (firstActive && !selectId) {
              this.activeShipment = firstActive;
              this.renderActiveShipmentsStrip();
              this.renderShipmentWorkspace();
            } else {
              this.renderEmptyWorkspace();
            }
          }

          if (this.activeTab === 'history') this.renderHistoryTable(this.shipments);
        }
      } catch (err) {
        this.showAlert('error', 'تعذر تحميل الشحنات: ' + (err.message || ''));
      }
    }

    static renderActiveShipmentsStrip() {
      if (!this.activeListContainer) return;
      if (!this.shipments || this.shipments.length === 0) {
        this.activeListContainer.innerHTML = '<div style="color:#64748B; font-size:0.88rem;">لا توجد شحنات مسجلة بعد. قم باختيار المورد وتسجيل أول شحنة أعلاه.</div>';
        return;
      }

      const shown = this.shipments.slice(0, 8);
      this.activeListContainer.innerHTML = shown.map(s => {
        const isSelected = this.activeShipment && this.activeShipment.id === s.id;
        const stBadge = this.renderInspectionBadge(s.inspectionStatus);
        const refLabel = s.shipmentReference || s.shipmentNumber;
        const seqPill = s.supplierShipmentSequence
          ? `<span class="qoc-badge qoc-badge-accepted" style="font-family:monospace; font-size:0.72rem;">${this.esc(s.supplierShipmentSequence)}</span>`
          : `<span class="qoc-badge qoc-badge-neutral" style="font-size:0.68rem;">سجل سابق</span>`;
        return `
          <button type="button" class="qoc-shipment-mini-card ${isSelected ? 'selected' : ''}" data-shipment-id="${s.id}">
            <div style="display:flex; justify-content:space-between; align-items:center; gap:6px; margin-bottom:6px; flex-wrap:wrap;">
              <div style="display:flex; align-items:center; gap:5px;">
                <strong style="font-family:monospace; color:#0F2A5C; font-size:0.9rem;">${this.esc(refLabel)}</strong>
                ${seqPill}
              </div>
              ${stBadge}
            </div>
            <div style="font-size:0.84rem; font-weight:700; color:#1E293B; margin-bottom:3px;">
              ${this.esc(s.supplierName)} <span style="color:#1D4ED8; font-family:monospace;">(${this.esc(s.supplierCode)})</span>
            </div>
            ${s.materialName ? `<div style="font-size:0.74rem; color:#475569; margin-bottom:4px; white-space:nowrap; overflow:hidden; text-overflow:ellipsis;">📦 ${this.esc(s.materialName)}</div>` : ''}
            <div style="font-size:0.75rem; color:#64748B; display:flex; gap:10px; flex-wrap:wrap;">
              <span>الدفعات: <b>${s.totalBatchesCount}</b></span>
              <span style="color:#059669;">مقبول: <b>${s.acceptedBatchesCount}</b></span>
              <span style="color:#DC2626;">مرفوض: <b>${s.rejectedBatchesCount}</b></span>
              <span style="color:#D97706;">معلق: <b>${s.pendingBatchesCount}</b></span>
            </div>
          </button>
        `;
      }).join('');

      this.activeListContainer.querySelectorAll('.qoc-shipment-mini-card').forEach(btn => {
        btn.addEventListener('click', () => {
          const id = parseInt(btn.getAttribute('data-shipment-id'), 10);
          const s = this.shipments.find(x => x.id === id);
          if (s) {
            this.activeShipment = s;
            this.renderActiveShipmentsStrip();
            this.renderShipmentWorkspace();
          }
        });
      });
    }

    static async handleCreateShipment() {
      this.clearAlert();
      const supplierId = parseInt(this.supplierSelect?.value || '', 10);
      if (!supplierId || isNaN(supplierId)) {
        this.showAlert('error', 'يجب اختيار المورد أولاً من القائمة المعتمدة.');
        this.supplierSelect?.focus();
        return;
      }

      const selectedOpt = this.supplierSelect.options[this.supplierSelect.selectedIndex];
      const supplierCode = selectedOpt ? selectedOpt.getAttribute('data-code') : null;
      const rawMaterialId = parseInt(this.materialIdInput?.value || '', 10);
      if (!rawMaterialId || isNaN(rawMaterialId)) {
        this.showAlert('error', 'يجب اختيار نوع المادة للشحنة قبل إنشاء الشحنة والدفعات.');
        this.toggleMaterialDropdown();
        return;
      }
      const regDateVal = this.regDateInput?.value;
      const notes = this.shipmentNotesInput?.value?.trim() || null;

      this.btnCreateShipment.disabled = true;
      try {
        const res = await window.ChatApi.createQocShipment({
          qocSupplierId: supplierId,
          supplierCode,
          rawMaterialId,
          registrationDate: regDateVal ? new Date(regDateVal).toISOString() : new Date().toISOString(),
          notes
        });
        if (res && res.success && res.data) {
          this.showAlert('success', res.message || `تم تسجيل الشحنة ${res.data.shipmentReference || res.data.shipmentNumber} بنجاح.`);
          if (this.shipmentNotesInput) this.shipmentNotesInput.value = '';
          this.clearSelectedMaterial();
          this._lastLocalMutationAt = Date.now();
          this.activeShipment = res.data;
          await Promise.all([this.loadStats(), this.loadShipments(res.data.id), this.refreshSequencePreview()]);
        } else {
          this.showAlert('error', res?.message || 'تعذر تسجيل الشحنة.');
        }
      } catch (err) {
        this.showAlert('error', err.message || 'حدث خطأ أثناء تسجيل الشحنة.');
      } finally {
        this.btnCreateShipment.disabled = false;
      }
    }

    static renderEmptyWorkspace() {
      if (!this.workspaceContainer) return;
      this.workspaceContainer.innerHTML = `
        <div class="qoc-card" style="text-align:center; padding:40px 20px; color:#64748B;">
          <div style="font-size:2.4rem; margin-bottom:10px;">📋</div>
          <h3 style="margin:0 0 6px; color:#0F2A5C;">اختر شحنة أو سجّل شحنة جديدة لبدء الفحص</h3>
          <p style="margin:0; font-size:0.86rem;">يقوم موظف ضبط الجودة باختيار المورد وإنشاء أرقام الدفعات وإجراء الاختبارات الثلاثة (النعومة، الرطوبة، اللون) دون تسجيل أوزان.</p>
        </div>
      `;
    }

    static renderShipmentWorkspace() {
      if (!this.workspaceContainer || !this.activeShipment) {
        this.renderEmptyWorkspace();
        return;
      }

      const s = this.activeShipment;
      const isCompleted = s.inspectionStatus === 'COMPLETED';
      const completedBatches = s.acceptedBatchesCount + s.rejectedBatchesCount;
      const pct = s.totalBatchesCount > 0 ? Math.round((completedBatches / s.totalBatchesCount) * 100) : 0;
      const regDateStr = s.registrationDate ? new Date(s.registrationDate).toLocaleString('ar-EG') : '—';
      const dispRef = s.shipmentReference || s.shipmentNumber;
      const hasSeq = !!s.supplierShipmentSequence;
      const shipSeq = hasSeq ? s.supplierShipmentSequence : (s.batchPrefix || s.supplierCode);

      const addBatchCardHtml = isCompleted ? `
        <div class="qoc-alert qoc-alert-success" style="display:flex; justify-content:space-between; align-items:center; flex-wrap:wrap; gap:8px;">
          <span>✅ تم إنهاء فحص هذه الشحنة بتاريخ ${s.completedAt ? this.esc(new Date(s.completedAt).toLocaleString('ar-EG')) : '—'} بواسطة <b>${this.esc(s.completedBy || '—')}</b> — الشحنة مقفلة ومحوّلة للمستودع.</span>
          <span class="qoc-badge qoc-badge-completed">${this.esc(s.warehouseImportStatusAr)}</span>
        </div>
      ` : (hasSeq ? `
        <div class="qoc-card">
          <div class="qoc-card-header">
            <div>
              <h3 class="qoc-card-title">➕ إضافة دفعة جديدة للشحنة (بنفس رقم الشحنة)</h3>
              <p class="qoc-card-subtitle">تستخدم كل دفعة تحت هذه الشحنة رقم الشحنة نفسه (<b style="font-family:monospace;">${this.esc(shipSeq)}</b>) كمعرف لها بدون أي لاحقة إضافية، وتُحفظ كسجل مستقل باختباراتها الثلاثة ووزنها في المستودع.</p>
            </div>
            <span class="qoc-batch-preview-pill">${this.esc(shipSeq)}</span>
          </div>
          <div class="qoc-form-grid">
            <div class="qoc-field">
              <label class="qoc-label">رقم الدفعة (مطابق لرقم الشحنة تلقائياً)</label>
              <div class="qoc-batch-locked-num">
                <span>${this.esc(shipSeq)}</span>
                <span style="font-size:0.72rem; color:#FFFFFF; font-family:inherit; font-weight:700;">🔒 تلقائي</span>
              </div>
            </div>
            <div class="qoc-field">
              <label class="qoc-label">نوع المادة (موروث تلقائياً من الشحنة)</label>
              <div class="qoc-inherited-material-pill">
                <span>🔒</span>
                <span>${this.esc(s.materialName || 'سجل سابق بدون مادة محددة')}</span>
              </div>
            </div>
            <div class="qoc-field">
              <label class="qoc-label" for="qoc-batch-notes-input">ملاحظات الدفعة (اختياري)</label>
              <input type="text" id="qoc-batch-notes-input" class="qoc-input" placeholder="ملاحظات الفحص الظاهري..." maxlength="500">
            </div>
          </div>
          <div style="margin-top:14px; display:flex; justify-content:flex-end;">
            <button type="button" id="qoc-btn-add-batch" class="qoc-btn qoc-btn-primary">
              <span>إضافة دفعة جديدة (${this.esc(shipSeq)})</span>
            </button>
          </div>
        </div>
      ` : `
        <div class="qoc-card">
          <div class="qoc-card-header">
            <div>
              <h3 class="qoc-card-title">➕ إضافة دفعة جديدة (سجل سابق)</h3>
              <p class="qoc-card-subtitle">أدخل الرقم التسلسلي للدفعة (مثال: 001)، وسيقوم النظام بتوليد <b style="font-family:monospace;">${this.esc(shipSeq)}-001</b> تلقائياً.</p>
            </div>
            <span class="qoc-batch-preview-pill" id="qoc-batch-live-preview">${this.esc(shipSeq)}-___</span>
          </div>
          <div class="qoc-form-grid">
            <div class="qoc-field">
              <label class="qoc-label" for="qoc-batch-seq-input">معرف / رقم الدفعة التسلسلي <span class="qoc-req">*</span></label>
              <div class="qoc-batch-seq-group">
                <span class="qoc-batch-prefix">${this.esc(shipSeq)}-</span>
                <input type="text" id="qoc-batch-seq-input" class="qoc-input" placeholder="001" maxlength="40" autocomplete="off">
              </div>
            </div>
            <div class="qoc-field">
              <label class="qoc-label">نوع المادة</label>
              <div class="qoc-inherited-material-pill">
                <span>🔒</span>
                <span>${this.esc(s.materialName || 'سجل سابق بدون مادة محددة')}</span>
              </div>
            </div>
            <div class="qoc-field">
              <label class="qoc-label" for="qoc-batch-notes-input">ملاحظات الدفعة (اختياري)</label>
              <input type="text" id="qoc-batch-notes-input" class="qoc-input" placeholder="ملاحظات الفحص الظاهري..." maxlength="500">
            </div>
          </div>
          <div style="margin-top:14px; display:flex; justify-content:flex-end;">
            <button type="button" id="qoc-btn-add-batch" class="qoc-btn qoc-btn-primary">
              <span>إضافة الدفعة وفتح اختبارات الجودة الثلاثة</span>
            </button>
          </div>
        </div>
      `);

      const batchListArr = s.batches || [];
      const batchesHtml = batchListArr.length === 0
        ? `<div class="qoc-batches-list" id="qoc-batches-list"><div class="qoc-card" id="qoc-batches-empty" style="text-align:center; padding:30px; color:#64748B;">لم تتم إضافة أي دفعات لهذه الشحنة بعد.</div></div>`
        : `<div class="qoc-batches-list" id="qoc-batches-list">${batchListArr.map((b, i) => this.renderBatchCardHtml(b, isCompleted, i, batchListArr.length)).join('')}</div>`;

      const canComplete = !isCompleted && s.canCompleteInspection;
      let completeHint = '';
      if (isCompleted) {
        completeHint = 'تم إنهاء الفحص وإرسال الشحنة إلى صفحة استيراد المواد الخام بالمستودعات.';
      } else if (s.totalBatchesCount === 0) {
        completeHint = 'أضف دفعة واحدة على الأقل لإتاحة زر إنهاء فحص الشحنة.';
      } else if (s.pendingBatchesCount > 0) {
        completeHint = `يتبقى ${s.pendingBatchesCount} دفعة لم تكتمل اختباراتها الثلاثة الإلزامية (النعومة، الرطوبة، اللون).`;
      } else {
        completeHint = 'اكتملت جميع الاختبارات الثلاثة لكل الدفعات. يمكنك مراجعة النتائج وإنهاء فحص الشحنة الآن.';
      }

      const completeFooterHtml = isCompleted ? '' : `
        <div class="qoc-complete-bar ${canComplete ? 'ready' : ''}" id="qoc-complete-bar">
          <div>
            <div id="qoc-complete-title" style="font-weight:800; color:${canComplete ? '#065F46' : '#0F2A5C'}; font-size:0.96rem;">
              ${canComplete ? '✅ الشحنة جاهزة لإنهاء الفحص' : '⏳ بانتظار استكمال جميع الفحوصات الإلزامية'}
            </div>
            <div id="qoc-complete-hint" style="font-size:0.82rem; color:#475569; margin-top:2px;">${this.esc(completeHint)}</div>
          </div>
          <button type="button" id="qoc-btn-complete-shipment" class="qoc-btn qoc-btn-success" ${canComplete ? '' : 'disabled'} style="padding:12px 24px; font-size:0.95rem;">
            <span>إنهاء فحص الشحنة — Complete Shipment Inspection</span>
          </button>
        </div>
      `;

      this.workspaceContainer.innerHTML = `
        <div class="qoc-shipment-banner">
          <div class="qoc-shipment-banner-top">
            <div>
              <div style="display:flex; align-items:center; gap:10px; flex-wrap:wrap; margin-bottom:6px;">
                <span class="qoc-shipment-number-pill">${this.esc(dispRef)}</span>
                ${s.supplierShipmentSequence ? `<span class="qoc-badge" style="background:#10B981; color:#FFFFFF; font-family:monospace; font-size:0.86rem; border:none;">رقم الشحنة/الدفعة: ${this.esc(s.supplierShipmentSequence)}</span>` : '<span class="qoc-badge qoc-badge-pending">سجل سابق قبل التحديث</span>'}
                <span id="qoc-banner-insp-badge">${this.renderInspectionBadge(s.inspectionStatus)}</span>
                <span id="qoc-banner-imp-badge">${this.renderImportBadge(s.warehouseImportStatus)}</span>
              </div>
              <h2 style="margin:4px 0 0; font-size:1.3rem; font-weight:900;">
                المورد: ${this.esc(s.supplierName)} <span style="color:#FACC15; font-family:monospace;">(${this.esc(s.supplierCode)})</span>
              </h2>
              <div style="font-size:0.88rem; color:#FEF08A; font-weight:700; margin-top:4px;">
                نوع المادة: ${this.esc(s.materialName || 'غير محدد (سجل سابق)')}${s.materialClassificationAr ? ' — ' + this.esc(s.materialClassificationAr) : ''}
              </div>
              <div style="font-size:0.82rem; color:#CBD5E1; margin-top:4px;">تاريخ التسجيل: ${this.esc(regDateStr)}${s.notes ? ' | ملاحظات: ' + this.esc(s.notes) : ''}</div>
            </div>
            <div style="font-size:0.78rem; background:rgba(250,204,21,0.18); border:1px solid rgba(250,204,21,0.5); color:#FEF08A; padding:6px 12px; border-radius:10px; font-weight:700;">
              ⚖️ لا يتم تسجيل أوزان في ضبط الجودة (مسؤولية المستودع فقط)
            </div>
          </div>
          <div class="qoc-shipment-meta-grid">
            <div class="qoc-banner-stat">
              <div class="qoc-banner-stat-label">إجمالي الدفعات</div>
              <div class="qoc-banner-stat-val" id="qoc-stat-total">${s.totalBatchesCount}</div>
            </div>
            <div class="qoc-banner-stat" style="border-color:rgba(134,239,172,0.5);">
              <div class="qoc-banner-stat-label" style="color:#BBF7D0;">الدفعات المقبولة</div>
              <div class="qoc-banner-stat-val" id="qoc-stat-accepted" style="color:#4ADE80;">${s.acceptedBatchesCount}</div>
            </div>
            <div class="qoc-banner-stat" style="border-color:rgba(252,165,165,0.5);">
              <div class="qoc-banner-stat-label" style="color:#FECACA;">الدفعات المرفوضة</div>
              <div class="qoc-banner-stat-val" id="qoc-stat-rejected" style="color:#FCA5A5;">${s.rejectedBatchesCount}</div>
            </div>
            <div class="qoc-banner-stat" style="border-color:rgba(253,224,71,0.5);">
              <div class="qoc-banner-stat-label" style="color:#FEF08A;">الدفعات المعلقة</div>
              <div class="qoc-banner-stat-val" id="qoc-stat-pending" style="color:#FDE047;">${s.pendingBatchesCount}</div>
            </div>
          </div>
          <div class="qoc-progress-wrap">
            <div style="display:flex; justify-content:space-between; font-size:0.78rem; color:#E2E8F0;">
              <span>تقدم فحص الشحنة</span>
              <span id="qoc-progress-text"><b>${completedBatches} / ${s.totalBatchesCount}</b> دفعات مكتملة الفحص (${pct}%)</span>
            </div>
            <div class="qoc-progress-track">
              <div class="qoc-progress-fill" id="qoc-progress-fill" style="width:${pct}%;"></div>
            </div>
          </div>
        </div>

        ${addBatchCardHtml}
        ${batchesHtml}
        ${completeFooterHtml}
      `;

      this.bindWorkspaceEvents(s, isCompleted);
    }

    static renderBatchCardHtml(b, shipmentCompleted, batchIndex = 0, totalBatches = 1) {
      const statusCls = b.inspectionStatus === 'ACCEPTED'
        ? 'is-accepted'
        : (b.inspectionStatus === 'REJECTED' ? 'is-rejected' : 'is-pending');

      const pendingWithRejectNote = (b.inspectionStatus === 'PENDING' && b.hasAnyRejectedTest)
        ? '<span class="qoc-badge qoc-badge-rejected" style="font-size:0.72rem;">يوجد فحص مرفوض — أكمل باقي الفحوصات</span>'
        : '';

      const importBadge = b.isImportedToWarehouse
        ? `<span class="qoc-badge qoc-badge-completed">تم الاستيراد للمستودع (${b.warehouseInitialQuantity != null ? Number(b.warehouseInitialQuantity).toFixed(3) + ' كجم' : ''})</span>`
        : '';

      const indexPill = totalBatches > 1
        ? `<span class="qoc-batch-index-pill">دفعة #${batchIndex + 1}</span>`
        : '';

      const rowsHtml = MANDATORY_TESTS.map(def => {
        const tr = (b.testResults || []).find(t => t.testType === def.testType) || { result: 'PENDING', notes: '' };
        const isAcc = tr.result === 'ACCEPTED';
        const isRej = tr.result === 'REJECTED';
        return `
          <tr data-test-type="${def.testType}">
            <td style="width:28%;">
              <strong style="color:#0F2A5C; font-size:0.94rem;">${def.nameAr}</strong>
              <span style="color:#64748B; font-size:0.78rem; margin-right:6px;">(${def.nameEn})</span>
            </td>
            <td style="width:34%;">
              <div class="qoc-test-choices">
                <button type="button"
                  class="qoc-choice-btn accept-btn ${isAcc ? 'selected' : ''}"
                  data-batch-id="${b.id}"
                  data-test-type="${def.testType}"
                  data-result="ACCEPTED"
                  ${shipmentCompleted ? 'disabled' : ''}>
                  <span>✓ مقبول</span>
                </button>
                <button type="button"
                  class="qoc-choice-btn reject-btn ${isRej ? 'selected' : ''}"
                  data-batch-id="${b.id}"
                  data-test-type="${def.testType}"
                  data-result="REJECTED"
                  ${shipmentCompleted ? 'disabled' : ''}>
                  <span>✗ مرفوض</span>
                </button>
              </div>
            </td>
            <td style="width:22%;" class="qoc-test-status-cell">
              ${isAcc ? '<span class="qoc-badge qoc-badge-accepted">Accepted – مقبول</span>'
                : (isRej ? '<span class="qoc-badge qoc-badge-rejected">Rejected – مرفوض</span>'
                : '<span class="qoc-badge qoc-badge-pending">لم يُحدد بعد</span>')}
            </td>
            <td style="width:16%; font-size:0.74rem; color:#64748B;" class="qoc-test-meta-cell">
              ${tr.testedBy ? `${this.esc(tr.testedBy)}<br>${tr.testedAt ? this.esc(new Date(tr.testedAt).toLocaleDateString('ar-EG')) : ''}` : '—'}
            </td>
          </tr>
        `;
      }).join('');

      return `
        <div class="qoc-batch-card ${statusCls}" data-batch-id="${b.id}">
          <div class="qoc-batch-card-head">
            <div style="display:flex; align-items:center; gap:10px; flex-wrap:wrap;" class="qoc-batch-head-badges">
              <span class="qoc-batch-num">${this.esc(b.BatchNumber || b.batchNumber)}</span>
              <span class="qoc-batch-idx-slot">${indexPill}</span>
              <span class="qoc-batch-status-slot">${this.renderBatchStatusBadge(b.inspectionStatus)}</span>
              <span class="qoc-badge qoc-badge-neutral qoc-batch-tests-count">الفحوصات: ${b.completedTestsCount} / 3</span>
              ${b.materialName ? `<span class="qoc-badge qoc-badge-neutral">📦 ${this.esc(b.materialName)}</span>` : ''}
              <span class="qoc-batch-rej-note-slot">${pendingWithRejectNote}</span>
              ${importBadge}
            </div>
            <div style="display:flex; align-items:center; gap:8px;">
              ${!shipmentCompleted ? `<button type="button" class="qoc-btn qoc-btn-ghost qoc-btn-del-batch" data-batch-id="${b.id}" style="color:#DC2626; padding:6px 10px; font-size:0.8rem;">🗑 حذف</button>` : ''}
            </div>
          </div>
          <table class="qoc-test-table">
            <thead>
              <tr>
                <th>الاختبار الإلزامي (Test)</th>
                <th>النتيجة (Result)</th>
                <th>الحالة المسجلة</th>
                <th>الفاحص</th>
              </tr>
            </thead>
            <tbody>${rowsHtml}</tbody>
          </table>
          ${b.notes ? `<div style="padding:8px 16px; font-size:0.8rem; color:#475569; background:#F8FAFC; border-top:1px solid #E2E8F0;">📝 ملاحظة: ${this.esc(b.notes)}</div>` : ''}
        </div>
      `;
    }

    static bindBatchCardEvents(cardEl, shipmentId, isCompleted) {
      if (!cardEl || isCompleted) return;
      cardEl.querySelectorAll('.qoc-btn-del-batch').forEach(btn => {
        btn.addEventListener('click', (e) => {
          e.preventDefault();
          const bId = parseInt(btn.getAttribute('data-batch-id'), 10);
          this.handleDeleteBatch(shipmentId, bId);
        });
      });

      cardEl.querySelectorAll('.qoc-choice-btn').forEach(btn => {
        btn.addEventListener('click', (e) => {
          e.preventDefault();
          const bId = parseInt(btn.getAttribute('data-batch-id'), 10);
          const testType = btn.getAttribute('data-test-type');
          const result = btn.getAttribute('data-result');
          this.handleSaveSingleTest(bId, testType, result);
        });
      });
    }

    static bindWorkspaceEvents(shipment, isCompleted) {
      if (isCompleted) return;

      const seqInput = document.getElementById('qoc-batch-seq-input');
      const livePreview = document.getElementById('qoc-batch-live-preview');
      const batchPrefix = shipment.batchPrefix || shipment.supplierShipmentSequence || shipment.supplierCode;
      seqInput?.addEventListener('input', () => {
        const cleaned = seqInput.value.trim().toUpperCase().replace(/\s+/g, '');
        if (livePreview) {
          livePreview.textContent = cleaned ? `${batchPrefix}-${cleaned}` : `${batchPrefix}-___`;
        }
      });

      document.getElementById('qoc-btn-add-batch')?.addEventListener('click', (e) => {
        e.preventDefault();
        this.handleAddBatch(shipment.id);
      });
      seqInput?.addEventListener('keydown', (e) => {
        if (e.key === 'Enter') {
          e.preventDefault();
          this.handleAddBatch(shipment.id);
        }
      });
      document.getElementById('qoc-batch-notes-input')?.addEventListener('keydown', (e) => {
        if (e.key === 'Enter') {
          e.preventDefault();
          this.handleAddBatch(shipment.id);
        }
      });

      this.workspaceContainer.querySelectorAll('.qoc-batch-card').forEach(cardEl => {
        this.bindBatchCardEvents(cardEl, shipment.id, isCompleted);
      });

      document.getElementById('qoc-btn-complete-shipment')?.addEventListener('click', (e) => {
        e.preventDefault();
        this.openCompleteReviewModal(this.activeShipment || shipment);
      });
    }

    static updateShipmentSummaryInPlace(s) {
      const completedBatches = s.acceptedBatchesCount + s.rejectedBatchesCount;
      const pct = s.totalBatchesCount > 0 ? Math.round((completedBatches / s.totalBatchesCount) * 100) : 0;

      const setTxt = (id, val) => { const el = document.getElementById(id); if (el) el.textContent = String(val); };
      setTxt('qoc-stat-total', s.totalBatchesCount);
      setTxt('qoc-stat-accepted', s.acceptedBatchesCount);
      setTxt('qoc-stat-rejected', s.rejectedBatchesCount);
      setTxt('qoc-stat-pending', s.pendingBatchesCount);

      const progText = document.getElementById('qoc-progress-text');
      if (progText) progText.innerHTML = `<b>${completedBatches} / ${s.totalBatchesCount}</b> دفعات مكتملة الفحص (${pct}%)`;
      const progFill = document.getElementById('qoc-progress-fill');
      if (progFill) progFill.style.width = `${pct}%`;

      const inspBadge = document.getElementById('qoc-banner-insp-badge');
      if (inspBadge) inspBadge.innerHTML = this.renderInspectionBadge(s.inspectionStatus);
      const impBadge = document.getElementById('qoc-banner-imp-badge');
      if (impBadge) impBadge.innerHTML = this.renderImportBadge(s.warehouseImportStatus);

      const isCompleted = s.inspectionStatus === 'COMPLETED';
      const canComplete = !isCompleted && s.canCompleteInspection;
      const compBar = document.getElementById('qoc-complete-bar');
      const compTitle = document.getElementById('qoc-complete-title');
      const compHint = document.getElementById('qoc-complete-hint');
      const compBtn = document.getElementById('qoc-btn-complete-shipment');
      if (compBar) compBar.classList.toggle('ready', !!canComplete);
      if (compTitle) {
        compTitle.style.color = canComplete ? '#065F46' : '#0F2A5C';
        compTitle.textContent = canComplete ? '✅ الشحنة جاهزة لإنهاء الفحص' : '⏳ بانتظار استكمال جميع الفحوصات الإلزامية';
      }
      if (compHint) {
        if (s.totalBatchesCount === 0) compHint.textContent = 'أضف دفعة واحدة على الأقل لإتاحة زر إنهاء فحص الشحنة.';
        else if (s.pendingBatchesCount > 0) compHint.textContent = `يتبقى ${s.pendingBatchesCount} دفعة لم تكتمل اختباراتها الثلاثة الإلزامية (النعومة، الرطوبة، اللون).`;
        else compHint.textContent = 'اكتملت جميع الاختبارات الثلاثة لكل الدفعات. يمكنك مراجعة النتائج وإنهاء فحص الشحنة الآن.';
      }
      if (compBtn) compBtn.disabled = !canComplete;

      // Keep in-memory list & top quick-picker strip synchronized without touching workspace DOM
      const idx = this.shipments.findIndex(x => x.id === s.id);
      if (idx >= 0) this.shipments[idx] = s;
      else this.shipments.unshift(s);
      this.renderActiveShipmentsStrip();
    }

    static refreshBatchIndexPills(batches) {
      const total = (batches || []).length;
      (batches || []).forEach((b, i) => {
        const card = this.workspaceContainer?.querySelector(`.qoc-batch-card[data-batch-id="${b.id}"]`);
        const slot = card?.querySelector('.qoc-batch-idx-slot');
        if (slot) slot.innerHTML = total > 1 ? `<span class="qoc-batch-index-pill">دفعة #${i + 1}</span>` : '';
      });
    }

    static updateBatchCardInPlace(batch, shipmentCompleted) {
      const card = this.workspaceContainer?.querySelector(`.qoc-batch-card[data-batch-id="${batch.id}"]`);
      if (!card) return false;

      card.classList.remove('is-accepted', 'is-rejected', 'is-pending');
      card.classList.add(batch.inspectionStatus === 'ACCEPTED'
        ? 'is-accepted'
        : (batch.inspectionStatus === 'REJECTED' ? 'is-rejected' : 'is-pending'));

      const statusSlot = card.querySelector('.qoc-batch-status-slot');
      if (statusSlot) statusSlot.innerHTML = this.renderBatchStatusBadge(batch.inspectionStatus);

      const countEl = card.querySelector('.qoc-batch-tests-count');
      if (countEl) countEl.textContent = `الفحوصات: ${batch.completedTestsCount} / 3`;

      const rejSlot = card.querySelector('.qoc-batch-rej-note-slot');
      if (rejSlot) {
        rejSlot.innerHTML = (batch.inspectionStatus === 'PENDING' && batch.hasAnyRejectedTest)
          ? '<span class="qoc-badge qoc-badge-rejected" style="font-size:0.72rem;">يوجد فحص مرفوض — أكمل باقي الفحوصات</span>'
          : '';
      }

      MANDATORY_TESTS.forEach(def => {
        const tr = (batch.testResults || []).find(t => t.testType === def.testType) || { result: 'PENDING' };
        const row = card.querySelector(`tr[data-test-type="${def.testType}"]`);
        if (!row) return;
        const isAcc = tr.result === 'ACCEPTED';
        const isRej = tr.result === 'REJECTED';
        const accBtn = row.querySelector('.accept-btn');
        const rejBtn = row.querySelector('.reject-btn');
        if (accBtn) {
          accBtn.classList.toggle('selected', isAcc);
          accBtn.classList.remove('is-saving');
          accBtn.disabled = !!shipmentCompleted;
        }
        if (rejBtn) {
          rejBtn.classList.toggle('selected', isRej);
          rejBtn.classList.remove('is-saving');
          rejBtn.disabled = !!shipmentCompleted;
        }
        const statusCell = row.querySelector('.qoc-test-status-cell');
        if (statusCell) {
          statusCell.innerHTML = isAcc
            ? '<span class="qoc-badge qoc-badge-accepted">Accepted – مقبول</span>'
            : (isRej ? '<span class="qoc-badge qoc-badge-rejected">Rejected – مرفوض</span>'
            : '<span class="qoc-badge qoc-badge-pending">لم يُحدد بعد</span>');
        }
        const metaCell = row.querySelector('.qoc-test-meta-cell');
        if (metaCell) {
          metaCell.innerHTML = tr.testedBy
            ? `${this.esc(tr.testedBy)}<br>${tr.testedAt ? this.esc(new Date(tr.testedAt).toLocaleDateString('ar-EG')) : ''}`
            : '—';
        }
      });

      return true;
    }

    static async handleAddBatch(shipmentId) {
      this.clearAlert();
      const seqInput = document.getElementById('qoc-batch-seq-input');
      const notesInput = document.getElementById('qoc-batch-notes-input');
      const btn = document.getElementById('qoc-btn-add-batch');

      const hasSeq = !!(this.activeShipment && this.activeShipment.supplierShipmentSequence);
      const payload = { notes: notesInput?.value?.trim() || null };

      if (!hasSeq) {
        const seq = (seqInput?.value || '').trim();
        if (!seq) {
          this.showAlert('error', 'يرجى إدخال الرقم التسلسلي أو معرف الدفعة (مثال: 001).');
          seqInput?.focus();
          return;
        }
        payload.batchSequenceInput = seq;
      }

      const prevBatchIds = new Set(((this.activeShipment?.batches) || []).map(b => b.id));
      if (btn) btn.disabled = true;
      try {
        const res = await window.ChatApi.addQocBatch(shipmentId, payload);
        if (res && res.success && res.data) {
          this._lastLocalMutationAt = Date.now();
          this.activeShipment = res.data;
          if (notesInput) notesInput.value = '';
          if (seqInput) seqInput.value = '';
          const livePreview = document.getElementById('qoc-batch-live-preview');
          if (livePreview && !hasSeq) {
            const p = res.data.batchPrefix || res.data.supplierCode;
            livePreview.textContent = `${p}-___`;
          }

          // Append ONLY the newly created batch card in place (no full workspace wipe, zero scroll jump)
          const listEl = document.getElementById('qoc-batches-list');
          const batches = res.data.batches || [];
          const newBatch = batches.find(b => !prevBatchIds.has(b.id));
          if (listEl && newBatch) {
            const emptyEl = document.getElementById('qoc-batches-empty');
            if (emptyEl) emptyEl.remove();
            const wrapper = document.createElement('div');
            wrapper.innerHTML = this.renderBatchCardHtml(newBatch, false, batches.length - 1, batches.length);
            const cardNode = wrapper.firstElementChild;
            if (cardNode) {
              listEl.appendChild(cardNode);
              this.bindBatchCardEvents(cardNode, res.data.id, false);
            }
            this.refreshBatchIndexPills(batches);
          } else {
            this.renderShipmentWorkspace();
          }

          this.updateShipmentSummaryInPlace(res.data);
          this.showAlert('success', res.message || 'تم إضافة الدفعة بنجاح.');
          this.loadStats();
        } else {
          this.showAlert('error', res?.message || 'تعذر إضافة الدفعة.');
        }
      } catch (err) {
        this.showAlert('error', err.message || 'حدث خطأ أثناء إضافة الدفعة.');
      } finally {
        if (btn) btn.disabled = false;
      }
    }

    static async handleDeleteBatch(shipmentId, batchId) {
      if (!window.confirm('هل أنت متأكد من حذف هذه الدفعة واختباراتها من الشحنة؟')) return;
      this.clearAlert();
      try {
        const res = await window.ChatApi.deleteQocBatch(shipmentId, batchId);
        if (res && res.success && res.data) {
          this._lastLocalMutationAt = Date.now();
          this.activeShipment = res.data;

          // Remove ONLY the deleted batch card in place (zero scroll jump)
          const card = this.workspaceContainer?.querySelector(`.qoc-batch-card[data-batch-id="${batchId}"]`);
          if (card) card.remove();
          const batches = res.data.batches || [];
          if (batches.length === 0) {
            const listEl = document.getElementById('qoc-batches-list');
            if (listEl) {
              listEl.innerHTML = '<div class="qoc-card" id="qoc-batches-empty" style="text-align:center; padding:30px; color:#64748B;">لم تتم إضافة أي دفعات لهذه الشحنة بعد.</div>';
            }
          } else {
            this.refreshBatchIndexPills(batches);
          }

          this.updateShipmentSummaryInPlace(res.data);
          this.showAlert('success', res.message || 'تم حذف الدفعة.');
          this.loadStats();
        } else {
          this.showAlert('error', res?.message || 'تعذر حذف الدفعة.');
        }
      } catch (err) {
        this.showAlert('error', err.message || 'حدث خطأ أثناء حذف الدفعة.');
      }
    }

    static async handleSaveSingleTest(batchId, testType, result) {
      this.clearAlert();
      const row = this.workspaceContainer?.querySelector(`.qoc-batch-card[data-batch-id="${batchId}"] tr[data-test-type="${testType}"]`);
      const btns = row ? Array.from(row.querySelectorAll('.qoc-choice-btn')) : [];
      btns.forEach(b => { b.disabled = true; b.classList.add('is-saving'); });
      try {
        const res = await window.ChatApi.updateQocBatchTests(batchId, {
          tests: [{ testType, result }]
        });
        if (res && res.success && res.data) {
          this._lastLocalMutationAt = Date.now();
          this.activeShipment = res.data;
          const updatedBatch = (res.data.batches || []).find(b => b.id === batchId);
          // Update ONLY the affected batch card & summary counters in place — ZERO scroll jump!
          const updatedInPlace = updatedBatch && this.updateBatchCardInPlace(updatedBatch, res.data.inspectionStatus === 'COMPLETED');
          if (!updatedInPlace) {
            this.renderShipmentWorkspace();
          }
          this.updateShipmentSummaryInPlace(res.data);
          this.showAlert('success', res.message || 'تم حفظ نتيجة الفحص.');
          this.loadStats();
        } else {
          btns.forEach(b => { b.disabled = false; b.classList.remove('is-saving'); });
          this.showAlert('error', res?.message || 'تعذر حفظ نتيجة الفحص.');
        }
      } catch (err) {
        btns.forEach(b => { b.disabled = false; b.classList.remove('is-saving'); });
        this.showAlert('error', err.message || 'حدث خطأ أثناء حفظ نتيجة الفحص.');
      }
    }

    static openCompleteReviewModal(shipment) {
      if (!this.modalBackdrop || !this.modalTitle || !this.modalBody || !this.modalFoot) return;

      this.modalTitle.innerHTML = `مراجعة وتأكيد إنهاء فحص الشحنة: <span dir="ltr" style="white-space:nowrap; unicode-bidi:isolate;">${this.esc(shipment.shipmentReference || shipment.shipmentNumber)}</span>`;
      const allB = shipment.batches || [];
      const rows = allB.map((b, i) => {
        const testCells = MANDATORY_TESTS.map(def => {
          const tr = (b.testResults || []).find(t => t.testType === def.testType);
          return tr?.result === 'ACCEPTED'
            ? '<td style="color:#059669; font-weight:800;">✓ مقبول</td>'
            : '<td style="color:#DC2626; font-weight:800;">✗ مرفوض</td>';
        }).join('');
        const idxTag = allB.length > 1 ? ` <span class="qoc-batch-index-pill">#${i + 1}</span>` : '';
        return `
          <tr>
            <td style="font-family:monospace; font-weight:900;">${this.esc(b.batchNumber)}${idxTag}</td>
            ${testCells}
            <td>${this.renderBatchStatusBadge(b.inspectionStatus)}</td>
          </tr>
        `;
      }).join('');

      const rejWarning = shipment.rejectedBatchesCount > 0
        ? `<div class="qoc-alert qoc-alert-warning" style="margin-top:12px;">⚠️ تحتوي هذه الشحنة على <b>${shipment.rejectedBatchesCount}</b> دفعة مرفوضة. ستظهر بوضوح كـ <b>مرفوضة</b> في قسم المستودعات ولن يُسمح بإضافتها للمخزون القابل للاستخدام.</div>`
        : '';

      this.modalBody.innerHTML = `
        <div style="margin-bottom:12px; font-size:0.9rem; line-height:1.7;">
          المرجع: <b style="font-family:monospace;">${this.esc(shipment.shipmentReference || shipment.shipmentNumber)}</b> |
          تسلسل المورد: <b style="font-family:monospace;">${this.esc(shipment.supplierShipmentSequence || '—')}</b> |
          المورد: <b>${this.esc(shipment.supplierName)} (${this.esc(shipment.supplierCode)})</b><br>
          المادة: <b>${this.esc(shipment.materialName || '—')}</b> |
          إجمالي الدفعات: <b>${shipment.totalBatchesCount}</b> |
          <span style="color:#059669;">مقبول: <b>${shipment.acceptedBatchesCount}</b></span> |
          <span style="color:#DC2626;">مرفوض: <b>${shipment.rejectedBatchesCount}</b></span>
        </div>
        <div class="qoc-table-wrap">
          <table class="qoc-table">
            <thead>
              <tr>
                <th>رقم الدفعة</th>
                <th>النعومة</th>
                <th>الرطوبة</th>
                <th>اللون</th>
                <th>قرار الدفعة</th>
              </tr>
            </thead>
            <tbody>${rows}</tbody>
          </table>
        </div>
        ${rejWarning}
      `;

      this.modalFoot.innerHTML = `
        <button type="button" class="qoc-btn qoc-btn-outline" id="qoc-confirm-cancel-btn">تراجع للمراجعة</button>
        <button type="button" class="qoc-btn qoc-btn-success" id="qoc-confirm-complete-btn">تأكيد وإنهاء فحص الشحنة</button>
      `;

      let isSubmittingComplete = false;
      document.getElementById('qoc-confirm-cancel-btn')?.addEventListener('click', () => this.closeModal());
      document.getElementById('qoc-confirm-complete-btn')?.addEventListener('click', async () => {
        if (isSubmittingComplete) return;
        const confirmBtn = document.getElementById('qoc-confirm-complete-btn');
        isSubmittingComplete = true;
        if (confirmBtn) {
          confirmBtn.disabled = true;
          confirmBtn.textContent = '⏳ جاري إنهاء الفحص...';
        }
        try {
          const res = await window.ChatApi.completeQocShipment(shipment.id);
          if (res && res.success && res.data) {
            this.closeModal();
            this._lastLocalMutationAt = Date.now();
            this.showAlert('success', res.message || 'تم إنهاء فحص الشحنة وإرسالها للمستودعات بنجاح.');
            this.activeShipment = res.data;
            await Promise.all([this.loadStats(), this.loadShipments(res.data.id)]);
            window.dispatchEvent(new CustomEvent('facestone:warehouse-inventory-changed'));
          } else {
            if (confirmBtn) {
              confirmBtn.disabled = false;
              confirmBtn.textContent = 'تأكيد وإنهاء فحص الشحنة';
            }
            this.showAlert('error', res?.message || 'تعذر إنهاء فحص الشحنة.');
          }
        } catch (err) {
          if (confirmBtn) {
            confirmBtn.disabled = false;
            confirmBtn.textContent = 'تأكيد وإنهاء فحص الشحنة';
          }
          this.showAlert('error', err.message || 'حدث خطأ أثناء إنهاء فحص الشحنة.');
        } finally {
          isSubmittingComplete = false;
        }
      });

      this.modalBody.scrollTop = 0;
      this.modalBackdrop.style.display = 'flex';
      document.body.classList.add('qoc-modal-open');
    }

    static openShipmentDetailsModal(shipment) {
      if (!this.modalBackdrop || !this.modalTitle || !this.modalBody || !this.modalFoot) return;
      this.modalTitle.innerHTML = `تفاصيل شحنة ضبط الجودة: <span dir="ltr" style="white-space:nowrap; unicode-bidi:isolate;">${this.esc(shipment.shipmentReference || shipment.shipmentNumber)}</span>`;
      const allB = shipment.batches || [];
      const rows = allB.map((b, i) => {
        const tests = MANDATORY_TESTS.map(def => {
          const tr = (b.testResults || []).find(t => t.testType === def.testType);
          if (tr?.result === 'ACCEPTED') return '<td style="color:#059669; font-weight:800;">✓ مقبول</td>';
          if (tr?.result === 'REJECTED') return '<td style="color:#DC2626; font-weight:800;">✗ مرفوض</td>';
          return '<td style="color:#D97706;">معلق</td>';
        }).join('');
        const idxTag = allB.length > 1 ? ` <span class="qoc-batch-index-pill">#${i + 1}</span>` : '';
        return `
          <tr>
            <td style="font-family:monospace; font-weight:900;">${this.esc(b.batchNumber)}${idxTag}</td>
            <td class="qoc-mat-col">${this.esc(b.materialName || 'غير محدد')}</td>
            ${tests}
            <td>${this.renderBatchStatusBadge(b.inspectionStatus)}</td>
            <td>${b.isImportedToWarehouse ? `<span class="qoc-badge qoc-badge-completed">مستورد (${b.warehouseInitialQuantity != null ? Number(b.warehouseInitialQuantity).toFixed(3) + ' كجم' : ''})</span>` : '—'}</td>
          </tr>
        `;
      }).join('');

      this.modalBody.innerHTML = `
        <div style="display:flex; gap:10px; flex-wrap:wrap; align-items:center; margin-bottom:14px;">
          ${shipment.supplierShipmentSequence ? `<span class="qoc-badge qoc-badge-accepted" style="font-family:monospace;">تسلسل: ${this.esc(shipment.supplierShipmentSequence)}</span>` : '<span class="qoc-badge qoc-badge-neutral">سجل سابق</span>'}
          ${this.renderInspectionBadge(shipment.inspectionStatus)}
          ${this.renderImportBadge(shipment.warehouseImportStatus)}
          <span style="font-size:0.86rem;">المورد: <b>${this.esc(shipment.supplierName)} (${this.esc(shipment.supplierCode)})</b></span>
          <span style="font-size:0.86rem;">| المادة: <b>${this.esc(shipment.materialName || '—')}</b></span>
        </div>
        <div class="qoc-table-wrap">
          <table class="qoc-table">
            <thead>
              <tr>
                <th>رقم الدفعة</th>
                <th>المادة</th>
                <th>النعومة</th>
                <th>الرطوبة</th>
                <th>اللون</th>
                <th>حالة الفحص</th>
                <th>حالة المستودع</th>
              </tr>
            </thead>
            <tbody>${rows || '<tr><td colspan="7" style="text-align:center;">لا توجد دفعات</td></tr>'}</tbody>
          </table>
        </div>
      `;

      this.modalFoot.innerHTML = `
        <button type="button" class="qoc-btn qoc-btn-primary" id="qoc-open-in-workspace-btn">فتح في مساحة العمل</button>
        <button type="button" class="qoc-btn qoc-btn-outline" id="qoc-detail-close-btn">إغلاق</button>
      `;

      document.getElementById('qoc-detail-close-btn')?.addEventListener('click', () => this.closeModal());
      document.getElementById('qoc-open-in-workspace-btn')?.addEventListener('click', () => {
        this.activeShipment = shipment;
        this.closeModal();
        this.switchTab('workspace');
        this.renderActiveShipmentsStrip();
        this.renderShipmentWorkspace();
      });

      this.modalBody.scrollTop = 0;
      this.modalBackdrop.style.display = 'flex';
      document.body.classList.add('qoc-modal-open');
    }

    static closeModal() {
      if (this.modalBackdrop) this.modalBackdrop.style.display = 'none';
      document.body.classList.remove('qoc-modal-open');
    }

    static async loadHistory() {
      if (!this.histTbody) return;
      this.histTbody.innerHTML = '<tr><td colspan="8" style="text-align:center; padding:24px; color:#64748B;">جاري تحميل سجل الشحنات...</td></tr>';

      const params = {};
      if (this.histSearch?.value?.trim()) params.search = this.histSearch.value.trim();
      if (this.histSupplier?.value && this.histSupplier.value !== 'ALL') params.supplierCode = this.histSupplier.value;
      if (this.histStatus?.value && this.histStatus.value !== 'ALL') params.status = this.histStatus.value;
      if (this.histImportStatus?.value && this.histImportStatus.value !== 'ALL') params.importStatus = this.histImportStatus.value;

      try {
        const res = await window.ChatApi.getQocShipments(params);
        if (res && res.success && Array.isArray(res.data)) {
          this.renderHistoryTable(res.data);
        } else {
          this.histTbody.innerHTML = `<tr><td colspan="8" style="text-align:center; padding:24px; color:#DC2626;">${this.esc(res?.message || 'تعذر تحميل السجل.')}</td></tr>`;
        }
      } catch (err) {
        this.histTbody.innerHTML = `<tr><td colspan="8" style="text-align:center; padding:24px; color:#DC2626;">${this.esc(err.message || '')}</td></tr>`;
      }
    }

    static renderHistoryTable(list) {
      if (!this.histTbody) return;
      if (!list || list.length === 0) {
        this.histTbody.innerHTML = '<tr><td colspan="9" style="text-align:center; padding:28px; color:#64748B;">لا توجد شحنات مطابقة للفلاتر المحددة.</td></tr>';
        return;
      }

      this.histTbody.innerHTML = list.map(s => `
        <tr>
          <td><strong style="font-family:monospace; color:#0F2A5C;">${this.esc(s.shipmentReference || s.shipmentNumber)}</strong>${s.isLegacyRecord ? '<br><small style="color:#92400E;">سجل سابق</small>' : ''}</td>
          <td>${s.supplierShipmentSequence ? `<span class="qoc-badge qoc-badge-accepted" style="font-family:monospace;">${this.esc(s.supplierShipmentSequence)}</span>` : '—'}</td>
          <td>${this.esc(s.supplierName)} <span class="qoc-badge qoc-badge-neutral" style="font-family:monospace;">${this.esc(s.supplierCode)}</span></td>
          <td style="font-size:0.8rem; max-width:200px;">${this.esc(s.materialName || '—')}</td>
          <td style="white-space:nowrap;">${s.registrationDate ? this.esc(new Date(s.registrationDate).toLocaleDateString('ar-EG')) : '—'}</td>
          <td>
            <span style="color:#059669; font-weight:800;">✓ ${s.acceptedBatchesCount}</span> /
            <span style="color:#DC2626; font-weight:800;">✗ ${s.rejectedBatchesCount}</span> /
            <span style="color:#D97706; font-weight:800;">⏳ ${s.pendingBatchesCount}</span>
          </td>
          <td>${this.renderInspectionBadge(s.inspectionStatus)}</td>
          <td>${this.renderImportBadge(s.warehouseImportStatus)}</td>
          <td>
            <button type="button" class="qoc-btn qoc-btn-outline qoc-btn-view-shipment" data-id="${s.id}" style="padding:5px 12px; font-size:0.78rem;">عرض التفاصيل</button>
          </td>
        </tr>
      `).join('');

      this.histTbody.querySelectorAll('.qoc-btn-view-shipment').forEach(btn => {
        btn.addEventListener('click', () => {
          const id = parseInt(btn.getAttribute('data-id'), 10);
          const s = list.find(x => x.id === id);
          if (s) this.openShipmentDetailsModal(s);
        });
      });
    }

    static renderInspectionBadge(st) {
      if (st === 'COMPLETED') return '<span class="qoc-badge qoc-badge-completed">اكتمل الفحص</span>';
      if (st === 'INSPECTION_IN_PROGRESS') return '<span class="qoc-badge qoc-badge-pending">جاري الفحص</span>';
      return '<span class="qoc-badge qoc-badge-neutral">في انتظار الفحص</span>';
    }

    static renderImportBadge(st) {
      if (st === 'AVAILABLE_FOR_IMPORT') return '<span class="qoc-badge qoc-badge-accepted">متاح للاستيراد</span>';
      if (st === 'PARTIALLY_IMPORTED') return '<span class="qoc-badge qoc-badge-pending">مستورد جزئياً</span>';
      if (st === 'FULLY_IMPORTED') return '<span class="qoc-badge qoc-badge-completed">مستورد بالكامل</span>';
      if (st === 'ALL_BATCHES_REJECTED') return '<span class="qoc-badge qoc-badge-rejected">جميع الدفعات مرفوضة</span>';
      return '<span class="qoc-badge qoc-badge-neutral">بانتظار فحص QOC</span>';
    }

    static renderBatchStatusBadge(st) {
      if (st === 'ACCEPTED') return '<span class="qoc-badge qoc-badge-accepted">✓ مقبول (Accepted)</span>';
      if (st === 'REJECTED') return '<span class="qoc-badge qoc-badge-rejected">✗ مرفوض (Rejected)</span>';
      return '<span class="qoc-badge qoc-badge-pending">⏳ معلق (Pending)</span>';
    }

    static esc(str) {
      return String(str ?? '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
    }

    static debounce(fn, ms) {
      let timer = null;
      return (...args) => {
        clearTimeout(timer);
        timer = setTimeout(() => fn.apply(this, args), ms);
      };
    }
  }

  window.QocApp = QocApp;
})();
