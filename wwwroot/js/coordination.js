/**
 * FaceStone Centralized Coordinator Department Hub (قسم التنسيق والمتابعة)
 * 5 Main Sections: Company | Factory | Suppliers | CEO (محمد علي ضحا) | Clients
 * Exact 3 Task Statuses: معلقة (SUSPENDED) | جاري التنفيذ (PROCESSING) | مكتملة (COMPLETED)
 * Preserves legacy chat-originated CoordinationTasks (TSK-*) inside dedicated archive modal.
 */
class CoordinationApp {
  static isInitialized = false;
  static currentView = 'main-hub'; // main-hub | hub | entities | entity-tasks | ceo | folder | supervision
  static currentCategory = null; // COMPANY | FACTORY | SUPPLIERS | CLIENTS | CEO
  static currentEntity = null;
  static currentFolder = null;

  // Supervision (الرقابة) read-only state
  static supItems = [];
  static supPage = 1;
  static supTotalPages = 1;
  static supFiltersLoaded = false;
  static supAutoRefreshTimer = null;
  static supLiveDebounceTimer = null;
  static supSignalRBound = false;
  static supActivePreviewBlobUrl = null;
  static supActivePreviewAtt = null;
  static supActiveTxKey = null;
  static supIsLoading = false;

  static entityStatusFilter = 'ALL';
  static entityTasksSearch = '';
  static entitiesSearch = '';
  static ceoStatusFilter = 'ALL';
  static ceoSearch = '';
  static folderStatusFilter = 'ALL';
  static folderSearch = '';

  static editingEntityId = null;
  static editingFolderId = null;
  static createTaskContext = null; // { category, entityId, folderId, label }
  static createTaskStatus = 'SUSPENDED';
  static activeHubTaskId = null;
  static followUpSelectedStatus = 'SUSPENDED';
  static activeLegacyTaskId = null;

  static categoryMeta = {
    COMPANY: {
      titleAr: 'الشركة',
      subEn: 'Company',
      desc: 'إدارة ومتابعة المهام المشتركة مع موظفي الشركة وإضافة موظفين جدد',
      addLabel: '+ إضافة موظف',
      emptyIcon: '👥',
      emptyTitle: 'لا يوجد موظفون مسجلون حالياً',
      emptySub: 'يمكنك إضافة موظف جديد باستخدام زر «+ إضافة موظف».'
    },
    FACTORY: {
      titleAr: 'المصنع',
      subEn: 'Factory',
      desc: 'إدارة ومتابعة المهام المشتركة مع مسؤولي وموظفي المصنع وإضافة موظفين جدد',
      addLabel: '+ إضافة موظف',
      emptyIcon: '🏭',
      emptyTitle: 'لا يوجد موظفون مسجلون في المصنع حالياً',
      emptySub: 'يمكنك إضافة موظف جديد باستخدام زر «+ إضافة موظف».'
    },
    SUPPLIERS: {
      titleAr: 'الموردين',
      subEn: 'Suppliers',
      desc: 'الموردون المعتمدون المستوردون من قاعدة بيانات FaceStone لمتابعة المهام والتوريدات',
      addLabel: null,
      emptyIcon: '🚚',
      emptyTitle: 'لا يوجد موردون متاحون',
      emptySub: 'لم يتم العثور على سجلات موردين في قاعدة البيانات.'
    },
    CEO: {
      titleAr: 'محمد علي ضحا',
      subEn: 'CEO',
      desc: 'ملفات المهام المجمعة مع نسب الإنجاز، والمهام المنفصلة والمتابعة مع المدير التنفيذي',
      addLabel: null
    },
    CLIENTS: {
      titleAr: 'العملاء',
      subEn: 'Clients',
      desc: 'إضافة العملاء ومتابعة كافة المهام المشتركة والتواصل مع كل عميل بشكل مستقل',
      addLabel: '+ إضافة عميل',
      emptyIcon: '🤝',
      emptyTitle: 'لا يوجد عملاء مسجلون بعد',
      emptySub: 'هذه الصفحة فارغة حالياً دون أي بيانات تجريبية. اضغط «+ إضافة عميل» لإضافة أول عميل.'
    }
  };

  static init() {
    if (!this.isInitialized) {
      this.isInitialized = true;
      this.bindEvents();
      this.setupSignalR();
    }
    this.navigateToMainHub();
  }

  static updateUserBadge(user) {
    if (!user) return;
    const nameEl = document.getElementById('coordination-user-name');
    const roleEl = document.getElementById('coordination-user-role');
    const avatarEl = document.getElementById('coordination-user-avatar');
    const displayName = user.fullName || user.username || 'المنسق';
    if (nameEl) nameEl.textContent = displayName;
    if (roleEl) roleEl.textContent = user.department || user.role || 'منسق النظام';
    if (avatarEl) {
      const initials = displayName.trim().split(/\s+/).map(w => w[0]).slice(0, 2).join('').toUpperCase();
      avatarEl.textContent = initials || 'FS';
    }
  }

  static bindEvents() {
    document.getElementById('coordination-back-to-departments-btn')?.addEventListener('click', () => {
      this.stopSupervisionAutoRefresh();
      if (window.ChatApp) window.ChatApp.showView('departments');
    });

    document.getElementById('coord-btn-refresh-main')?.addEventListener('click', () => this.loadMainHubStats());
    document.getElementById('coord-btn-refresh-hub')?.addEventListener('click', () => this.loadHubSummary());
    document.getElementById('coord-btn-notifications')?.addEventListener('click', () => this.openNotificationsModal());
    document.getElementById('coord-btn-legacy-tasks')?.addEventListener('click', () => this.openLegacyTasksModal());

    // Supervision controls (strictly read-only)
    document.getElementById('coord-sup-btn-refresh')?.addEventListener('click', () => this.loadSupervisionTransactions(true));
    document.getElementById('coord-sup-btn-apply')?.addEventListener('click', () => { this.supPage = 1; this.loadSupervisionTransactions(false); });
    document.getElementById('coord-sup-btn-clear')?.addEventListener('click', () => this.clearSupervisionFilters());
    document.getElementById('coord-sup-btn-prev')?.addEventListener('click', () => {
      if (this.supPage > 1) { this.supPage--; this.loadSupervisionTransactions(false); }
    });
    document.getElementById('coord-sup-btn-next')?.addEventListener('click', () => {
      if (this.supPage < this.supTotalPages) { this.supPage++; this.loadSupervisionTransactions(false); }
    });
    document.getElementById('coord-sup-page-size')?.addEventListener('change', () => {
      this.supPage = 1;
      this.loadSupervisionTransactions(false);
    });
    document.getElementById('coord-sup-sort')?.addEventListener('change', () => this.renderSupervisionTable());
    ['coord-sup-dept', 'coord-sup-type', 'coord-sup-status', 'coord-sup-employee', 'coord-sup-has-att', 'coord-sup-date-from', 'coord-sup-date-to'].forEach(id => {
      document.getElementById(id)?.addEventListener('change', () => {
        this.supPage = 1;
        this.loadSupervisionTransactions(false);
      });
    });
    const supSearchDeb = this.debounce(() => {
      this.supPage = 1;
      this.loadSupervisionTransactions(false);
    }, 350);
    ['coord-sup-search', 'coord-sup-ref', 'coord-sup-shipment', 'coord-sup-batch', 'coord-sup-material'].forEach(id => {
      document.getElementById(id)?.addEventListener('input', () => supSearchDeb());
    });

    document.getElementById('coord-sup-drawer-close')?.addEventListener('click', () => this.closeSupervisionDrawer());
    document.getElementById('coord-sup-drawer-close-foot')?.addEventListener('click', () => this.closeSupervisionDrawer());
    document.getElementById('coord-sup-drawer-backdrop')?.addEventListener('click', (e) => {
      if (e.target?.id === 'coord-sup-drawer-backdrop') this.closeSupervisionDrawer();
    });
    document.getElementById('coord-sup-preview-close')?.addEventListener('click', () => this.closeSupervisionPreview());
    document.getElementById('coord-sup-preview-close-foot')?.addEventListener('click', () => this.closeSupervisionPreview());
    document.getElementById('coord-sup-preview-download')?.addEventListener('click', () => {
      if (this.supActivePreviewAtt) this.downloadSupervisionAttachment(this.supActivePreviewAtt);
    });

    // Entities view controls
    document.getElementById('coord-entities-back-btn')?.addEventListener('click', () => this.navigateToHub());
    document.getElementById('coord-entities-add-btn')?.addEventListener('click', () => this.openAddEntityModal(this.currentCategory));

    const entSearch = document.getElementById('coord-entities-search');
    if (entSearch) {
      const deb = this.debounce((val) => {
        this.entitiesSearch = val;
        this.loadEntities(this.currentCategory);
      }, 280);
      entSearch.addEventListener('input', (e) => deb(e.target.value.trim()));
    }

    // Entity Tasks view controls
    document.getElementById('coord-entity-tasks-back-btn')?.addEventListener('click', () => {
      if (this.currentCategory) this.openCategoryView(this.currentCategory);
      else this.navigateToHub();
    });
    document.getElementById('coord-entity-edit-btn')?.addEventListener('click', () => {
      if (this.currentEntity) this.openEditEntityModal(this.currentEntity);
    });
    document.getElementById('coord-entity-add-task-btn')?.addEventListener('click', () => {
      if (!this.currentEntity) return;
      this.openCreateTaskModal({
        category: this.currentEntity.category,
        entityId: this.currentEntity.id,
        folderId: null,
        label: `${this.categoryMeta[this.currentEntity.category]?.titleAr || ''} — ${this.currentEntity.nameAr}`
      });
    });

    document.querySelectorAll('#coord-entity-status-filters .coord-filter-pill').forEach(btn => {
      btn.addEventListener('click', () => {
        this.entityStatusFilter = btn.dataset.status || 'ALL';
        this.updateFilterPillState('#coord-entity-status-filters', this.entityStatusFilter);
        if (this.currentEntity) this.loadEntityTasks(this.currentEntity.id);
      });
    });

    const entTaskSearch = document.getElementById('coord-entity-tasks-search');
    if (entTaskSearch) {
      const deb = this.debounce((val) => {
        this.entityTasksSearch = val;
        if (this.currentEntity) this.loadEntityTasks(this.currentEntity.id);
      }, 280);
      entTaskSearch.addEventListener('input', (e) => deb(e.target.value.trim()));
    }

    // CEO view controls
    document.getElementById('coord-ceo-btn-new-folder')?.addEventListener('click', () => this.openCreateFolderModal());
    document.getElementById('coord-ceo-btn-new-task')?.addEventListener('click', () => {
      this.openCreateTaskModal({
        category: 'CEO',
        entityId: null,
        folderId: null,
        label: 'محمد علي ضحا (CEO) — مهمة منفصلة'
      });
    });

    document.querySelectorAll('#coord-ceo-status-filters .coord-filter-pill').forEach(btn => {
      btn.addEventListener('click', () => {
        this.ceoStatusFilter = btn.dataset.status || 'ALL';
        this.updateFilterPillState('#coord-ceo-status-filters', this.ceoStatusFilter);
        this.loadCeoOverview();
      });
    });

    const ceoSearch = document.getElementById('coord-ceo-tasks-search');
    if (ceoSearch) {
      const deb = this.debounce((val) => {
        this.ceoSearch = val;
        this.loadCeoOverview();
      }, 280);
      ceoSearch.addEventListener('input', (e) => deb(e.target.value.trim()));
    }

    // CEO Folder details view controls
    document.getElementById('coord-folder-edit-btn')?.addEventListener('click', () => {
      if (this.currentFolder) this.openEditFolderModal(this.currentFolder);
    });
    document.getElementById('coord-folder-add-task-btn')?.addEventListener('click', () => {
      if (!this.currentFolder) return;
      this.openCreateTaskModal({
        category: 'CEO',
        entityId: null,
        folderId: this.currentFolder.id,
        label: `ملف مهام: ${this.currentFolder.name} (${this.currentFolder.folderNumber})`
      });
    });

    document.querySelectorAll('#coord-folder-status-filters .coord-filter-pill').forEach(btn => {
      btn.addEventListener('click', () => {
        this.folderStatusFilter = btn.dataset.status || 'ALL';
        this.updateFilterPillState('#coord-folder-status-filters', this.folderStatusFilter);
        if (this.currentFolder) this.loadFolderDetail(this.currentFolder.id);
      });
    });

    const fldSearch = document.getElementById('coord-folder-tasks-search');
    if (fldSearch) {
      const deb = this.debounce((val) => {
        this.folderSearch = val;
        if (this.currentFolder) this.loadFolderDetail(this.currentFolder.id);
      }, 280);
      fldSearch.addEventListener('input', (e) => deb(e.target.value.trim()));
    }

    // Create task modal initial status buttons
    document.querySelectorAll('#coord-create-status-selector .coord-status-option').forEach(btn => {
      btn.addEventListener('click', () => {
        this.createTaskStatus = btn.dataset.status || 'SUSPENDED';
        document.querySelectorAll('#coord-create-status-selector .coord-status-option').forEach(b => {
          b.classList.toggle('selected', b.dataset.status === this.createTaskStatus);
        });
      });
    });

    // Forms
    document.getElementById('coord-form-entity')?.addEventListener('submit', (e) => this.handleEntityFormSubmit(e));
    document.getElementById('coord-form-folder')?.addEventListener('submit', (e) => this.handleFolderFormSubmit(e));
    document.getElementById('coord-form-create-task')?.addEventListener('submit', (e) => this.handleCreateTaskSubmit(e));

    // Close modals on backdrop click or Escape
    document.querySelectorAll('#coordination-page-root .coord-modal-backdrop').forEach(bd => {
      bd.addEventListener('click', (e) => {
        if (e.target === bd) {
          if (bd.id === 'coord-modal-task-details') this.closeTaskDetailsModal();
          else this.closeModal(bd.id);
        }
      });
    });

    document.addEventListener('keydown', (e) => {
      if (e.key !== 'Escape') return;
      const preview = document.getElementById('coord-sup-preview-modal');
      if (preview && preview.style.display === 'flex') {
        this.closeSupervisionPreview();
        return;
      }
      const openModals = Array.from(document.querySelectorAll('#coordination-page-root .coord-modal-backdrop'))
        .filter(m => m.style.display === 'flex');
      if (openModals.length > 0) {
        const top = openModals[openModals.length - 1];
        if (top.id === 'coord-modal-task-details') this.closeTaskDetailsModal();
        else this.closeModal(top.id);
        return;
      }
      if (document.getElementById('coord-sup-drawer-backdrop')?.classList.contains('open')) {
        this.closeSupervisionDrawer();
      }
    });
  }

  static setupSignalR() {
    if (!window.realTimeChat || !window.realTimeChat.hubConnection) {
      setTimeout(() => this.setupSignalR(), 1500);
      return;
    }
    if (this.supSignalRBound) return;
    this.supSignalRBound = true;
    const conn = window.realTimeChat.hubConnection;
    const onLiveActivity = () => this.scheduleSupervisionLiveRefresh();

    conn.on('OnNewCoordinationTask', (task) => {
      this.toast(`💬 مهمة محادثة جديدة: ${task.taskNumber}`, 'info');
      this.loadHubSummary();
      onLiveActivity();
    });
    conn.on('OnCoordinationNotification', (notif) => {
      this.toast(`🔔 ${notif.title || 'إشعار جديد'}`, 'info');
      this.loadHubSummary();
    });
    [
      'OnCoordinationTaskUpdated',
      'OnDepartmentDataChanged',
      'OnFormApprovalStatusChanged',
      'OnFormApproved',
      'OnFormRejected',
      'OnFormSubmittedForReview',
      'OnLaboratoryStatusChanged',
      'OnProductionOrderChanged',
      'ProductionOrderCreated',
      'OnQocShipmentChanged',
      'OnWarehouseInventoryChanged'
    ].forEach(evt => conn.on(evt, onLiveActivity));
  }

  /* ------------------------------------------------------------------------
     View Navigation
     ------------------------------------------------------------------------ */
  static showSubView(viewName) {
    this.currentView = viewName;
    if (viewName !== 'supervision') {
      this.stopSupervisionAutoRefresh();
    }
    const map = {
      'main-hub': 'coord-view-main-hub',
      hub: 'coord-view-hub',
      entities: 'coord-view-entities',
      'entity-tasks': 'coord-view-entity-tasks',
      ceo: 'coord-view-ceo',
      folder: 'coord-view-folder',
      supervision: 'coord-view-supervision'
    };
    Object.entries(map).forEach(([k, id]) => {
      const el = document.getElementById(id);
      if (el) el.style.display = k === viewName ? 'block' : 'none';
    });
  }

  static async navigateToMainHub() {
    this.currentCategory = null;
    this.currentEntity = null;
    this.currentFolder = null;
    this.showSubView('main-hub');
    await this.loadMainHubStats();
  }

  static async openTaskManagementHub() {
    this.currentCategory = null;
    this.currentEntity = null;
    this.currentFolder = null;
    this.showSubView('hub');
    await this.loadHubSummary();
  }

  static async navigateToHub() {
    await this.openTaskManagementHub();
  }

  static async openSupervisionView() {
    this.currentCategory = null;
    this.currentEntity = null;
    this.currentFolder = null;
    this.supPage = 1;
    this.showSubView('supervision');
    await this.loadSupervisionTransactions(true);
    this.startSupervisionAutoRefresh();
  }

  static async loadMainHubStats() {
    try {
      const [hubRes, supRes] = await Promise.all([
        ChatApi.getCoordinatorHubSummary(),
        ChatApi.getCoordinatorSupervisionTransactions({ page: 1, pageSize: 1 })
      ]);

      if (hubRes && hubRes.success && hubRes.data) {
        const d = hubRes.data;
        this.setText('coord-main-task-total', d.totalTasks ?? 0);
        this.setText('coord-main-task-suspended', d.suspendedTasks ?? 0);
        this.setText('coord-main-task-processing', d.processingTasks ?? 0);
        this.setText('coord-main-task-completed', d.completedTasks ?? 0);

        const notifBadge = document.getElementById('coord-notif-badge');
        if (notifBadge) {
          const cnt = d.unreadNotificationsCount || 0;
          notifBadge.style.display = cnt > 0 ? 'inline-flex' : 'none';
          notifBadge.textContent = cnt > 99 ? '99+' : String(cnt);
        }
        const legacyBadge = document.getElementById('coord-legacy-count-badge');
        if (legacyBadge) {
          const lcnt = d.legacyChatTasksCount || 0;
          legacyBadge.style.display = lcnt > 0 ? 'inline-flex' : 'none';
          legacyBadge.textContent = String(lcnt);
        }
      }

      if (supRes && supRes.success && supRes.data) {
        this.setText('coord-main-sup-total', supRes.data.overallTotalCount ?? 0);
        this.setText('coord-main-sup-att', supRes.data.withAttachmentsCount ?? 0);
      }
    } catch (err) {
      console.error('loadMainHubStats error:', err);
    }
  }

  static async openCategoryView(category) {
    if (category === 'CEO') {
      await this.openCeoView();
      return;
    }
    this.currentCategory = category;
    this.currentEntity = null;
    this.currentFolder = null;
    this.entitiesSearch = '';
    const searchEl = document.getElementById('coord-entities-search');
    if (searchEl) searchEl.value = '';

    const meta = this.categoryMeta[category];
    if (!meta) return;

    document.getElementById('coord-entities-breadcrumb').innerHTML = `
      <button type="button" class="coord-breadcrumb-link" onclick="CoordinationApp.navigateToMainHub()">لوحة التنسيق</button>
      <span class="coord-breadcrumb-sep">←</span>
      <button type="button" class="coord-breadcrumb-link" onclick="CoordinationApp.openTaskManagementHub()">إدارة المهام</button>
      <span class="coord-breadcrumb-sep">←</span>
      <span class="coord-breadcrumb-current">${this.esc(meta.titleAr)}</span>
    `;
    document.getElementById('coord-entities-title').innerHTML = `${this.getCategorySvg(category, 22)} <span>${this.esc(meta.titleAr)}</span> <span style="font-size:0.8rem; font-weight:700; color:#64748B;">(${this.esc(meta.subEn)})</span>`;
    document.getElementById('coord-entities-desc').textContent = meta.desc;

    const addBtn = document.getElementById('coord-entities-add-btn');
    if (addBtn) {
      if (meta.addLabel) {
        addBtn.style.display = 'inline-flex';
        addBtn.textContent = meta.addLabel;
      } else {
        addBtn.style.display = 'none';
      }
    }

    const supBanner = document.getElementById('coord-suppliers-db-banner');
    if (supBanner) supBanner.style.display = category === 'SUPPLIERS' ? 'flex' : 'none';

    this.showSubView('entities');
    await this.loadEntities(category);
  }

  static async openEntityTasksView(entityId) {
    this.entityStatusFilter = 'ALL';
    this.entityTasksSearch = '';
    const searchEl = document.getElementById('coord-entity-tasks-search');
    if (searchEl) searchEl.value = '';
    this.updateFilterPillState('#coord-entity-status-filters', 'ALL');

    this.showSubView('entity-tasks');
    await this.loadEntityTasks(entityId);
  }

  static async openCeoView() {
    this.currentCategory = 'CEO';
    this.currentEntity = null;
    this.currentFolder = null;
    this.ceoStatusFilter = 'ALL';
    this.ceoSearch = '';
    const searchEl = document.getElementById('coord-ceo-tasks-search');
    if (searchEl) searchEl.value = '';
    this.updateFilterPillState('#coord-ceo-status-filters', 'ALL');

    this.showSubView('ceo');
    await this.loadCeoOverview();
  }

  static async openFolderView(folderId) {
    this.currentCategory = 'CEO';
    this.folderStatusFilter = 'ALL';
    this.folderSearch = '';
    const searchEl = document.getElementById('coord-folder-tasks-search');
    if (searchEl) searchEl.value = '';
    this.updateFilterPillState('#coord-folder-status-filters', 'ALL');

    this.showSubView('folder');
    await this.loadFolderDetail(folderId);
  }

  /* ------------------------------------------------------------------------
     VIEW 1: HUB SUMMARY & 5 MAIN CARDS
     ------------------------------------------------------------------------ */
  static async loadHubSummary() {
    const grid = document.getElementById('coord-main-cards-grid');
    try {
      const res = await ChatApi.getCoordinatorHubSummary();
      if (!res || !res.success || !res.data) {
        if (grid) grid.innerHTML = `<div class="coord-empty-state" style="grid-column:1/-1;"><div class="coord-empty-title">${this.esc(res?.message || 'تعذر تحميل بيانات التنسيق.')}</div></div>`;
        return;
      }

      const d = res.data;
      this.setText('coord-hub-stat-total', d.totalTasks ?? 0);
      this.setText('coord-hub-stat-suspended', d.suspendedTasks ?? 0);
      this.setText('coord-hub-stat-processing', d.processingTasks ?? 0);
      this.setText('coord-hub-stat-completed', d.completedTasks ?? 0);

      const notifBadge = document.getElementById('coord-notif-badge');
      if (notifBadge) {
        const cnt = d.unreadNotificationsCount || 0;
        notifBadge.style.display = cnt > 0 ? 'inline-flex' : 'none';
        notifBadge.textContent = cnt > 99 ? '99+' : String(cnt);
      }

      const legacyBadge = document.getElementById('coord-legacy-count-badge');
      if (legacyBadge) {
        const lcnt = d.legacyChatTasksCount || 0;
        legacyBadge.style.display = lcnt > 0 ? 'inline-flex' : 'none';
        legacyBadge.textContent = String(lcnt);
      }

      if (!grid) return;
      const categories = d.categories || [];
      grid.innerHTML = categories.map(cat => {
        const isCeo = cat.category === 'CEO';
        let countLabel = '';
        if (isCeo) countLabel = `${cat.foldersCount} ملف · ${cat.separateTasksCount} منفصلة`;
        else if (cat.category === 'SUPPLIERS') countLabel = `${cat.entitiesCount} مورد`;
        else if (cat.category === 'CLIENTS') countLabel = `${cat.entitiesCount} عميل`;
        else countLabel = `${cat.entitiesCount} موظف`;

        return `
          <button type="button" class="coord-main-card ${isCeo ? 'card-ceo' : ''}" data-category="${this.esc(cat.category)}" onclick="CoordinationApp.openCategoryView('${this.esc(cat.category)}')">
            <div>
              <div class="coord-main-card-head">
                <div class="coord-main-card-icon">${this.getCategorySvg(cat.category, 26)}</div>
                <span class="coord-main-card-count">${countLabel}</span>
              </div>
              <h3 class="coord-main-card-title">${this.esc(cat.titleAr)}</h3>
              <span class="coord-main-card-sub">${this.esc(cat.subtitleEn)}</span>
              <div class="coord-main-card-stats">
                <span class="coord-mini-pill suspended">⏸️ ${cat.suspendedTasks} معلقة</span>
                <span class="coord-mini-pill processing">⚙️ ${cat.processingTasks} جاري التنفيذ</span>
                <span class="coord-mini-pill completed">✅ ${cat.completedTasks} مكتملة</span>
              </div>
            </div>
            <div class="coord-main-card-footer">
              <span>إجمالي المهام: ${cat.totalTasks}</span>
              <span>فتح القسم ←</span>
            </div>
          </button>
        `;
      }).join('');
    } catch (err) {
      console.error('loadHubSummary error:', err);
      if (grid) grid.innerHTML = `<div class="coord-empty-state" style="grid-column:1/-1;"><div class="coord-empty-title">تعذر الاتصال بالخادم.</div></div>`;
    }
  }

  /* ------------------------------------------------------------------------
     VIEW 2: CATEGORY ENTITIES (Company / Factory / Suppliers / Clients)
     ------------------------------------------------------------------------ */
  static async loadEntities(category) {
    const grid = document.getElementById('coord-entities-grid');
    if (!grid) return;
    grid.innerHTML = `<div style="grid-column:1/-1; text-align:center; padding:2rem; color:#64748B;">جاري التحميل...</div>`;

    try {
      const res = await ChatApi.getCoordinatorEntities(category, this.entitiesSearch);
      if (!res || !res.success) {
        grid.innerHTML = `<div class="coord-empty-state" style="grid-column:1/-1;"><div class="coord-empty-title">${this.esc(res?.message || 'تعذر تحميل البيانات.')}</div></div>`;
        return;
      }

      const items = res.data || [];
      if (items.length === 0) {
        const meta = this.categoryMeta[category] || {};
        grid.innerHTML = `
          <div class="coord-empty-state" style="grid-column:1/-1;">
            <div class="coord-empty-icon">${meta.emptyIcon || '📭'}</div>
            <div class="coord-empty-title">${this.entitiesSearch ? 'لا توجد نتائج مطابقة للبحث' : this.esc(meta.emptyTitle || 'لا توجد بيانات')}</div>
            <div class="coord-empty-sub">${this.entitiesSearch ? 'جرّب تغيير كلمة البحث.' : this.esc(meta.emptySub || '')}</div>
            ${!this.entitiesSearch && meta.addLabel ? `<button type="button" class="coord-btn coord-btn-gold" onclick="CoordinationApp.openAddEntityModal('${this.esc(category)}')">${this.esc(meta.addLabel)}</button>` : ''}
          </div>
        `;
        return;
      }

      grid.innerHTML = items.map(e => {
        const isSup = e.category === 'SUPPLIERS';
        const isClient = e.category === 'CLIENTS';
        const avClass = isSup ? 'supplier' : (isClient ? 'client' : '');
        const avText = isSup && e.supplierCode ? this.esc(e.supplierCode) : this.getInitials(e.nameAr, e.nameEn);
        const dbBadge = isSup
          ? `<div class="coord-entity-db-chip">ID: ${e.supplierId ?? e.qocSupplierId ?? e.id}${e.supplierMasterCode ? ` · ${this.esc(e.supplierMasterCode)}` : ''}${e.supplierCode ? ` · ${this.esc(e.supplierCode)}` : ''}</div>`
          : '';

        return `
          <div class="coord-entity-card" role="button" tabindex="0" onclick="CoordinationApp.openEntityTasksView(${e.id})">
            <div>
              <div class="coord-entity-card-top">
                <div class="coord-entity-avatar ${avClass}">${avText}</div>
                <div style="min-width:0;">
                  <h3 class="coord-entity-name">${this.esc(e.nameAr)}</h3>
                  ${e.nameEn ? `<div class="coord-entity-meta" dir="ltr" style="text-align:right;">${this.esc(e.nameEn)}</div>` : ''}
                  ${e.titleOrRole ? `<div class="coord-entity-meta">${this.esc(e.titleOrRole)}</div>` : ''}
                  ${dbBadge}
                </div>
              </div>
              <div class="coord-main-card-stats" style="margin:0.5rem 0 0;">
                <span class="coord-mini-pill suspended">⏸️ ${e.suspendedTasks}</span>
                <span class="coord-mini-pill processing">⚙️ ${e.processingTasks}</span>
                <span class="coord-mini-pill completed">✅ ${e.completedTasks}</span>
                <span class="coord-mini-pill neutral">الإجمالي: ${e.totalTasks}</span>
              </div>
            </div>
            <div class="coord-entity-card-foot">
              <span>${e.lastTaskUpdatedAt ? `آخر تحديث: ${this.formatDateShort(e.lastTaskUpdatedAt)}` : 'لا توجد مهام بعد'}</span>
              <span>عرض المهام ←</span>
            </div>
          </div>
        `;
      }).join('');
    } catch (err) {
      console.error('loadEntities error:', err);
      grid.innerHTML = `<div class="coord-empty-state" style="grid-column:1/-1;"><div class="coord-empty-title">خطأ في الاتصال بالخادم.</div></div>`;
    }
  }

  /* ------------------------------------------------------------------------
     VIEW 3: ENTITY TASKS PAGE
     ------------------------------------------------------------------------ */
  static async loadEntityTasks(entityId) {
    const listEl = document.getElementById('coord-entity-tasks-list');
    if (listEl) listEl.innerHTML = `<div style="text-align:center; padding:2rem; color:#64748B;">جاري تحميل المهام...</div>`;

    try {
      const res = await ChatApi.getCoordinatorEntityById(entityId, {
        status: this.entityStatusFilter,
        search: this.entityTasksSearch
      });

      if (!res || !res.success || !res.data) {
        if (listEl) listEl.innerHTML = `<div class="coord-empty-state"><div class="coord-empty-title">${this.esc(res?.message || 'تعذر تحميل البيانات.')}</div></div>`;
        return;
      }

      const en = res.data.entity;
      const tasks = res.data.tasks || [];
      this.currentEntity = en;
      this.currentCategory = en.category;

      const meta = this.categoryMeta[en.category] || { titleAr: en.categoryLabel };
      document.getElementById('coord-entity-tasks-breadcrumb').innerHTML = `
        <button type="button" class="coord-breadcrumb-link" onclick="CoordinationApp.navigateToMainHub()">لوحة التنسيق</button>
        <span class="coord-breadcrumb-sep">←</span>
        <button type="button" class="coord-breadcrumb-link" onclick="CoordinationApp.openTaskManagementHub()">إدارة المهام</button>
        <span class="coord-breadcrumb-sep">←</span>
        <button type="button" class="coord-breadcrumb-link" onclick="CoordinationApp.openCategoryView('${this.esc(en.category)}')">${this.esc(meta.titleAr)}</button>
        <span class="coord-breadcrumb-sep">←</span>
        <span class="coord-breadcrumb-current">${this.esc(en.nameAr)}</span>
      `;

      const av = document.getElementById('coord-entity-detail-avatar');
      if (av) {
        av.className = `coord-entity-avatar ${en.category === 'SUPPLIERS' ? 'supplier' : en.category === 'CLIENTS' ? 'client' : ''}`;
        av.textContent = en.category === 'SUPPLIERS' && en.supplierCode ? en.supplierCode : this.getInitials(en.nameAr, en.nameEn);
      }

      this.setText('coord-entity-detail-name', en.nameAr);
      const parts = [];
      if (en.nameEn) parts.push(en.nameEn);
      if (en.titleOrRole) parts.push(en.titleOrRole);
      if (en.category === 'SUPPLIERS') {
        if (en.supplierCode) parts.push(`كود QOC: ${en.supplierCode}`);
        if (en.supplierMasterCode) parts.push(`كود المورد: ${en.supplierMasterCode}`);
        if (en.supplierId) parts.push(`ID: ${en.supplierId}`);
      }
      if (en.phone) parts.push(`📞 ${en.phone}`);
      if (en.email) parts.push(`✉️ ${en.email}`);
      this.setText('coord-entity-detail-meta', parts.join(' · ') || meta.titleAr);

      const editBtn = document.getElementById('coord-entity-edit-btn');
      if (editBtn) editBtn.style.display = en.category === 'SUPPLIERS' ? 'none' : 'inline-flex';

      const kpi = document.getElementById('coord-entity-kpi-grid');
      if (kpi) {
        kpi.innerHTML = `
          <div class="coord-kpi-tile light kpi-gold"><div><div class="coord-kpi-label">إجمالي المهام</div><div class="coord-kpi-val">${en.totalTasks}</div></div><div class="coord-kpi-icon">📋</div></div>
          <div class="coord-kpi-tile light kpi-suspended"><div><div class="coord-kpi-label">معلقة</div><div class="coord-kpi-val" style="color:#B45309;">${en.suspendedTasks}</div></div><div class="coord-kpi-icon">⏸️</div></div>
          <div class="coord-kpi-tile light kpi-processing"><div><div class="coord-kpi-label">جاري التنفيذ</div><div class="coord-kpi-val" style="color:#0369A1;">${en.processingTasks}</div></div><div class="coord-kpi-icon">⚙️</div></div>
          <div class="coord-kpi-tile light kpi-completed"><div><div class="coord-kpi-label">مكتملة</div><div class="coord-kpi-val" style="color:#047857;">${en.completedTasks}</div></div><div class="coord-kpi-icon">✅</div></div>
        `;
      }

      if (!listEl) return;
      if (tasks.length === 0) {
        listEl.innerHTML = `
          <div class="coord-empty-state">
            <div class="coord-empty-icon">📭</div>
            <div class="coord-empty-title">${this.entityStatusFilter !== 'ALL' || this.entityTasksSearch ? 'لا توجد مهام مطابقة للتصفية' : 'لا توجد مهام مسجلة حالياً'}</div>
            <div class="coord-empty-sub">يمكنك إنشاء مهمة جديدة ومباشرة المتابعة مع «${this.esc(en.nameAr)}».</div>
            <button type="button" class="coord-btn coord-btn-gold" onclick="document.getElementById('coord-entity-add-task-btn').click()">+ إضافة مهمة جديدة</button>
          </div>
        `;
        return;
      }

      listEl.innerHTML = tasks.map(t => this.renderTaskCard(t)).join('');
    } catch (err) {
      console.error('loadEntityTasks error:', err);
      if (listEl) listEl.innerHTML = `<div class="coord-empty-state"><div class="coord-empty-title">خطأ في الاتصال بالخادم.</div></div>`;
    }
  }

  /* ------------------------------------------------------------------------
     VIEW 4: CEO OVERVIEW (Folders + Separate Tasks)
     ------------------------------------------------------------------------ */
  static async loadCeoOverview() {
    const foldersGrid = document.getElementById('coord-ceo-folders-grid');
    const sepList = document.getElementById('coord-ceo-separate-tasks-list');
    if (foldersGrid) foldersGrid.innerHTML = `<div style="grid-column:1/-1; text-align:center; padding:1.5rem; color:#64748B;">جاري تحميل ملفات المهام...</div>`;
    if (sepList) sepList.innerHTML = `<div style="text-align:center; padding:1.5rem; color:#64748B;">جاري تحميل المهام المنفصلة...</div>`;

    try {
      const res = await ChatApi.getCoordinatorCeoOverview({
        status: this.ceoStatusFilter,
        search: this.ceoSearch
      });
      if (!res || !res.success || !res.data) {
        if (foldersGrid) foldersGrid.innerHTML = `<div class="coord-empty-state" style="grid-column:1/-1;"><div class="coord-empty-title">${this.esc(res?.message || 'تعذر التحميل.')}</div></div>`;
        return;
      }

      const d = res.data;
      const kpi = document.getElementById('coord-ceo-kpi-grid');
      if (kpi) {
        kpi.innerHTML = `
          <div class="coord-kpi-tile"><div><div class="coord-kpi-label">ملفات المهام</div><div class="coord-kpi-val">${d.foldersCount}</div></div><div class="coord-kpi-icon">📁</div></div>
          <div class="coord-kpi-tile"><div><div class="coord-kpi-label">مهام منفصلة</div><div class="coord-kpi-val">${d.separateTasksCount}</div></div><div class="coord-kpi-icon">📌</div></div>
          <div class="coord-kpi-tile"><div><div class="coord-kpi-label">معلقة</div><div class="coord-kpi-val" style="color:#FDE68A;">${d.suspendedTasks}</div></div><div class="coord-kpi-icon">⏸️</div></div>
          <div class="coord-kpi-tile"><div><div class="coord-kpi-label">جاري التنفيذ</div><div class="coord-kpi-val" style="color:#7DD3FC;">${d.processingTasks}</div></div><div class="coord-kpi-icon">⚙️</div></div>
          <div class="coord-kpi-tile"><div><div class="coord-kpi-label">مكتملة</div><div class="coord-kpi-val" style="color:#6EE7B7;">${d.completedTasks}</div></div><div class="coord-kpi-icon">✅</div></div>
        `;
      }

      const folders = d.folders || [];
      if (foldersGrid) {
        if (folders.length === 0) {
          foldersGrid.innerHTML = `
            <div class="coord-empty-state" style="grid-column:1/-1;">
              <div class="coord-empty-icon">📁</div>
              <div class="coord-empty-title">لا توجد ملفات مهام بعد</div>
              <div class="coord-empty-sub">اضغط «+ إنشاء ملف مهام» لتجميع عدة مهام مترابطة تحت ملف واحد مع تتبع نسبة الإنجاز.</div>
            </div>
          `;
        } else {
          foldersGrid.innerHTML = folders.map(f => `
            <div class="coord-folder-card" role="button" tabindex="0" onclick="CoordinationApp.openFolderView(${f.id})">
              <div style="display:flex; justify-content:space-between; align-items:center; gap:8px;">
                <span class="coord-task-num">${this.esc(f.folderNumber)}</span>
                <span style="font-size:0.78rem; font-weight:900; color:#059669;">${f.progressPercent}%</span>
              </div>
              <div>
                <h4 style="margin:0; font-size:1.05rem; font-weight:900; color:#111827;">📁 ${this.esc(f.name)}</h4>
                ${f.description ? `<p style="margin:4px 0 0; font-size:0.83rem; color:#64748B; line-height:1.45;">${this.esc(f.description)}</p>` : ''}
              </div>
              <div class="coord-progress-track">
                <div class="coord-progress-fill" style="width:${f.progressPercent}%;"></div>
              </div>
              <div class="coord-main-card-stats" style="margin:0;">
                <span class="coord-mini-pill neutral">الإجمالي: ${f.totalTasks}</span>
                <span class="coord-mini-pill suspended">⏸️ ${f.suspendedTasks}</span>
                <span class="coord-mini-pill processing">⚙️ ${f.processingTasks}</span>
                <span class="coord-mini-pill completed">✅ ${f.completedTasks}</span>
              </div>
              <div style="display:flex; justify-content:space-between; align-items:center; font-size:0.76rem; color:#64748B; border-top:1px solid #F1F5F9; padding-top:0.55rem;">
                <span>تاريخ الإنشاء: ${this.formatDateShort(f.createdAt)}</span>
                <span style="color:#0369A1; font-weight:800;">فتح الملف ←</span>
              </div>
            </div>
          `).join('');
        }
      }

      const sepTasks = d.separateTasks || [];
      if (sepList) {
        if (sepTasks.length === 0) {
          sepList.innerHTML = `
            <div class="coord-empty-state">
              <div class="coord-empty-icon">📌</div>
              <div class="coord-empty-title">لا توجد مهام منفصلة حالياً</div>
              <div class="coord-empty-sub">اضغط «+ إنشاء مهمة منفصلة» لإضافة مهمة مستقلة للمدير التنفيذي.</div>
            </div>
          `;
        } else {
          sepList.innerHTML = sepTasks.map(t => this.renderTaskCard(t)).join('');
        }
      }
    } catch (err) {
      console.error('loadCeoOverview error:', err);
      if (foldersGrid) foldersGrid.innerHTML = `<div class="coord-empty-state" style="grid-column:1/-1;"><div class="coord-empty-title">خطأ في الاتصال بالخادم.</div></div>`;
    }
  }

  /* ------------------------------------------------------------------------
     VIEW 5: CEO FOLDER DETAILS
     ------------------------------------------------------------------------ */
  static async loadFolderDetail(folderId) {
    const listEl = document.getElementById('coord-folder-tasks-list');
    if (listEl) listEl.innerHTML = `<div style="text-align:center; padding:2rem; color:#64748B;">جاري تحميل مهام الملف...</div>`;

    try {
      const res = await ChatApi.getCoordinatorCeoFolder(folderId, {
        status: this.folderStatusFilter,
        search: this.folderSearch
      });
      if (!res || !res.success || !res.data) {
        if (listEl) listEl.innerHTML = `<div class="coord-empty-state"><div class="coord-empty-title">${this.esc(res?.message || 'تعذر تحميل الملف.')}</div></div>`;
        return;
      }

      const f = res.data.folder;
      const tasks = res.data.tasks || [];
      this.currentFolder = f;

      document.getElementById('coord-folder-breadcrumb').innerHTML = `
        <button type="button" class="coord-breadcrumb-link" onclick="CoordinationApp.navigateToMainHub()">لوحة التنسيق</button>
        <span class="coord-breadcrumb-sep">←</span>
        <button type="button" class="coord-breadcrumb-link" onclick="CoordinationApp.openTaskManagementHub()">إدارة المهام</button>
        <span class="coord-breadcrumb-sep">←</span>
        <button type="button" class="coord-breadcrumb-link" onclick="CoordinationApp.openCeoView()">محمد علي ضحا (CEO)</button>
        <span class="coord-breadcrumb-sep">←</span>
        <span class="coord-breadcrumb-current">${this.esc(f.name)}</span>
      `;

      this.setText('coord-folder-detail-num', f.folderNumber);
      this.setText('coord-folder-detail-name', f.name);
      this.setText('coord-folder-detail-desc', f.description || `تاريخ الإنشاء: ${this.formatDate(f.createdAt)}`);
      const notesEl = document.getElementById('coord-folder-detail-notes');
      if (notesEl) notesEl.innerHTML = f.notes ? `<b>ملاحظات الملف:</b> ${this.esc(f.notes)}` : '';

      const kpi = document.getElementById('coord-folder-kpi-grid');
      if (kpi) {
        kpi.innerHTML = `
          <div class="coord-kpi-tile light kpi-gold"><div><div class="coord-kpi-label">إجمالي المهام</div><div class="coord-kpi-val">${f.totalTasks}</div></div><div class="coord-kpi-icon">📋</div></div>
          <div class="coord-kpi-tile light kpi-suspended"><div><div class="coord-kpi-label">معلقة</div><div class="coord-kpi-val" style="color:#B45309;">${f.suspendedTasks}</div></div><div class="coord-kpi-icon">⏸️</div></div>
          <div class="coord-kpi-tile light kpi-processing"><div><div class="coord-kpi-label">جاري التنفيذ</div><div class="coord-kpi-val" style="color:#0369A1;">${f.processingTasks}</div></div><div class="coord-kpi-icon">⚙️</div></div>
          <div class="coord-kpi-tile light kpi-completed"><div><div class="coord-kpi-label">مكتملة</div><div class="coord-kpi-val" style="color:#047857;">${f.completedTasks}</div></div><div class="coord-kpi-icon">✅</div></div>
        `;
      }

      const bar = document.getElementById('coord-folder-progress-bar');
      if (bar) bar.style.width = `${f.progressPercent}%`;
      this.setText('coord-folder-progress-pct', `${f.progressPercent}%`);

      if (!listEl) return;
      if (tasks.length === 0) {
        listEl.innerHTML = `
          <div class="coord-empty-state">
            <div class="coord-empty-icon">📭</div>
            <div class="coord-empty-title">لا توجد مهام داخل هذا الملف بعد</div>
            <div class="coord-empty-sub">اضغط «+ إضافة مهمة جديدة» لإضافة أول مهمة داخل ملف «${this.esc(f.name)}».</div>
            <button type="button" class="coord-btn coord-btn-gold" onclick="document.getElementById('coord-folder-add-task-btn').click()">+ إضافة مهمة جديدة</button>
          </div>
        `;
        return;
      }

      listEl.innerHTML = tasks.map(t => this.renderTaskCard(t)).join('');
    } catch (err) {
      console.error('loadFolderDetail error:', err);
      if (listEl) listEl.innerHTML = `<div class="coord-empty-state"><div class="coord-empty-title">خطأ في الاتصال بالخادم.</div></div>`;
    }
  }

  /* ------------------------------------------------------------------------
     Shared Task Card Renderer
     ------------------------------------------------------------------------ */
  static renderTaskCard(t) {
    const st = this.getHubStatusMeta(t.status);
    return `
      <div class="coord-task-card st-${this.esc(t.status)}">
        <div class="coord-task-top">
          <div style="min-width:0; flex:1;">
            <div style="display:flex; align-items:center; gap:6px; flex-wrap:wrap;">
              <span class="coord-task-num">${this.esc(t.taskNumber)}</span>
              ${t.completedAt ? `<span class="coord-mini-pill completed">تم الإكمال: ${this.formatDateShort(t.completedAt)}</span>` : ''}
            </div>
            <h4 class="coord-task-title">${this.esc(t.title)}</h4>
          </div>
          <span class="coord-status-badge st-${this.esc(t.status)}">${st.icon} ${st.label}</span>
        </div>

        ${t.description ? `<p class="coord-task-desc">${this.esc(t.description)}</p>` : ''}
        ${t.latestFollowUpNote ? `
          <div class="coord-latest-note">
            <b>آخر متابعة (${this.esc(t.latestFollowUpByName || 'المنسق')}):</b> ${this.esc(t.latestFollowUpNote)}
          </div>
        ` : ''}

        <div class="coord-task-meta-row">
          <div style="display:flex; gap:12px; flex-wrap:wrap;">
            <span>📅 الإنشاء: ${this.formatDate(t.createdAt)}</span>
            <span>🔄 آخر تحديث: ${this.formatDate(t.updatedAt)}</span>
            <span>📜 التحديثات: <b>${t.followUpsCount}</b></span>
          </div>
          <button type="button" class="coord-btn coord-btn-primary" style="padding:0.42rem 0.9rem; font-size:0.8rem;" onclick="CoordinationApp.openHubTaskDetail(${t.id})">
            📝 متابعة وتفاصيل
          </button>
        </div>
      </div>
    `;
  }

  /* ------------------------------------------------------------------------
     MODALS: Add / Edit Entity
     ------------------------------------------------------------------------ */
  static openAddEntityModal(category) {
    this.editingEntityId = null;
    this.currentCategory = category;
    const isClient = category === 'CLIENTS';
    this.setText('coord-modal-entity-title', isClient ? '+ إضافة عميل جديد' : '+ إضافة موظف جديد');
    document.getElementById('coord-form-entity')?.reset();
    this.openModal('coord-modal-entity');
  }

  static openEditEntityModal(entity) {
    this.editingEntityId = entity.id;
    this.currentCategory = entity.category;
    this.setText('coord-modal-entity-title', entity.category === 'CLIENTS' ? '✏️ تعديل بيانات العميل' : '✏️ تعديل بيانات الموظف');
    document.getElementById('coord-ent-name-ar').value = entity.nameAr || '';
    document.getElementById('coord-ent-name-en').value = entity.nameEn || '';
    document.getElementById('coord-ent-role').value = entity.titleOrRole || '';
    document.getElementById('coord-ent-phone').value = entity.phone || '';
    document.getElementById('coord-ent-email').value = entity.email || '';
    document.getElementById('coord-ent-notes').value = entity.notes || '';
    this.openModal('coord-modal-entity');
  }

  static async handleEntityFormSubmit(e) {
    e.preventDefault();
    const btn = document.getElementById('coord-ent-submit-btn');
    if (btn) { btn.disabled = true; btn.textContent = '⏳ جاري الحفظ...'; }

    const payload = {
      category: this.currentCategory,
      nameAr: document.getElementById('coord-ent-name-ar').value.trim(),
      nameEn: document.getElementById('coord-ent-name-en').value.trim() || null,
      titleOrRole: document.getElementById('coord-ent-role').value.trim() || null,
      phone: document.getElementById('coord-ent-phone').value.trim() || null,
      email: document.getElementById('coord-ent-email').value.trim() || null,
      notes: document.getElementById('coord-ent-notes').value.trim() || null
    };

    try {
      const res = this.editingEntityId
        ? await ChatApi.updateCoordinatorEntity(this.editingEntityId, payload)
        : await ChatApi.createCoordinatorEntity(payload);

      if (res && res.success) {
        this.closeModal('coord-modal-entity');
        this.toast(res.message || 'تم الحفظ بنجاح.', 'success');
        if (this.currentView === 'entity-tasks' && this.editingEntityId) {
          await this.loadEntityTasks(this.editingEntityId);
        } else {
          await this.loadEntities(this.currentCategory);
        }
      } else {
        this.toast(res?.message || 'تعذر حفظ البيانات.', 'error');
      }
    } catch (err) {
      this.toast(err.message || 'خطأ في الاتصال بالخادم.', 'error');
    } finally {
      if (btn) { btn.disabled = false; btn.textContent = 'حفظ البيانات'; }
    }
  }

  /* ------------------------------------------------------------------------
     MODALS: Create / Edit CEO Task Folder
     ------------------------------------------------------------------------ */
  static openCreateFolderModal() {
    this.editingFolderId = null;
    this.setText('coord-modal-folder-title', '+ إنشاء ملف مهام');
    document.getElementById('coord-form-folder')?.reset();
    this.openModal('coord-modal-folder');
  }

  static openEditFolderModal(folder) {
    this.editingFolderId = folder.id;
    this.setText('coord-modal-folder-title', '✏️ تعديل ملف المهام');
    document.getElementById('coord-fld-name').value = folder.name || '';
    document.getElementById('coord-fld-desc').value = folder.description || '';
    document.getElementById('coord-fld-notes').value = folder.notes || '';
    this.openModal('coord-modal-folder');
  }

  static async handleFolderFormSubmit(e) {
    e.preventDefault();
    const btn = document.getElementById('coord-fld-submit-btn');
    if (btn) { btn.disabled = true; btn.textContent = '⏳ جاري الحفظ...'; }

    const payload = {
      name: document.getElementById('coord-fld-name').value.trim(),
      description: document.getElementById('coord-fld-desc').value.trim() || null,
      notes: document.getElementById('coord-fld-notes').value.trim() || null
    };

    try {
      const res = this.editingFolderId
        ? await ChatApi.updateCoordinatorCeoFolder(this.editingFolderId, payload)
        : await ChatApi.createCoordinatorCeoFolder(payload);

      if (res && res.success) {
        this.closeModal('coord-modal-folder');
        this.toast(res.message || 'تم حفظ ملف المهام بنجاح.', 'success');
        if (this.currentView === 'folder' && this.editingFolderId) {
          await this.loadFolderDetail(this.editingFolderId);
        } else {
          await this.loadCeoOverview();
        }
      } else {
        this.toast(res?.message || 'تعذر حفظ الملف.', 'error');
      }
    } catch (err) {
      this.toast(err.message || 'خطأ في الاتصال بالخادم.', 'error');
    } finally {
      if (btn) { btn.disabled = false; btn.textContent = 'حفظ الملف'; }
    }
  }

  /* ------------------------------------------------------------------------
     MODAL: Create New Task
     ------------------------------------------------------------------------ */
  static openCreateTaskModal(ctx) {
    this.createTaskContext = ctx;
    this.createTaskStatus = 'SUSPENDED';
    document.getElementById('coord-form-create-task')?.reset();
    document.querySelectorAll('#coord-create-status-selector .coord-status-option').forEach(b => {
      b.classList.toggle('selected', b.dataset.status === 'SUSPENDED');
    });
    const banner = document.getElementById('coord-create-task-context');
    if (banner) banner.innerHTML = `<span>📌</span><span>الجهة / التصنيف: <b>${this.esc(ctx.label || '')}</b></span>`;
    this.openModal('coord-modal-create-task');
  }

  static async handleCreateTaskSubmit(e) {
    e.preventDefault();
    if (!this.createTaskContext) return;

    const btn = document.getElementById('coord-create-task-submit-btn');
    if (btn) { btn.disabled = true; btn.textContent = '⏳ جاري الحفظ...'; }

    const payload = {
      category: this.createTaskContext.category,
      entityId: this.createTaskContext.entityId || null,
      folderId: this.createTaskContext.folderId || null,
      title: document.getElementById('coord-task-title').value.trim(),
      description: document.getElementById('coord-task-desc').value.trim() || null,
      notes: document.getElementById('coord-task-notes').value.trim() || null,
      status: this.createTaskStatus
    };

    try {
      const res = await ChatApi.createCoordinatorHubTask(payload);
      if (res && res.success) {
        this.closeModal('coord-modal-create-task');
        this.toast(res.message || 'تم إنشاء المهمة بنجاح.', 'success');
        await this.refreshCurrentView();
      } else {
        this.toast(res?.message || 'تعذر إنشاء المهمة.', 'error');
      }
    } catch (err) {
      this.toast(err.message || 'خطأ في الاتصال بالخادم.', 'error');
    } finally {
      if (btn) { btn.disabled = false; btn.textContent = 'حفظ المهمة'; }
    }
  }

  /* ------------------------------------------------------------------------
     MODAL: Task Details & Chronological Follow-Up History
     ------------------------------------------------------------------------ */
  static async openHubTaskDetail(taskId) {
    this.activeHubTaskId = taskId;
    const body = document.getElementById('coord-modal-hub-task-body');
    if (body) body.innerHTML = `<div style="text-align:center; padding:2.5rem; color:#64748B;">جاري تحميل تفاصيل المهمة وسجل المتابعة...</div>`;
    this.openModal('coord-modal-hub-task');

    try {
      const res = await ChatApi.getCoordinatorHubTaskById(taskId);
      if (!res || !res.success || !res.data) {
        if (body) body.innerHTML = `<div class="coord-empty-state"><div class="coord-empty-title">${this.esc(res?.message || 'تعذر تحميل المهمة.')}</div></div>`;
        return;
      }
      this.renderHubTaskDetail(res.data);
    } catch (err) {
      if (body) body.innerHTML = `<div class="coord-empty-state"><div class="coord-empty-title">خطأ في الاتصال بالخادم.</div></div>`;
    }
  }

  static renderHubTaskDetail(data) {
    const t = data.task;
    const followUps = data.followUps || [];
    const st = this.getHubStatusMeta(t.status);
    this.followUpSelectedStatus = t.status;

    this.setText('coord-modal-hub-task-title', `تفاصيل ومتابعة المهمة: ${t.taskNumber}`);

    const body = document.getElementById('coord-modal-hub-task-body');
    if (!body) return;

    const assignedInfo = t.entityName
      ? `${this.esc(t.categoryLabel)} — ${this.esc(t.entityName)}${t.entityCode ? ` (${this.esc(t.entityCode)})` : ''}`
      : t.folderName
        ? `محمد علي ضحا (CEO) — ملف: ${this.esc(t.folderName)}`
        : 'محمد علي ضحا (CEO) — مهمة منفصلة';

    body.innerHTML = `
      <div style="display:flex; flex-direction:column; gap:1rem;">
        <!-- Header Summary -->
        <div style="background:#F8FAFC; border:1px solid #E2E8F0; border-radius:12px; padding:1rem;">
          <div style="display:flex; justify-content:space-between; align-items:flex-start; flex-wrap:wrap; gap:8px; margin-bottom:8px;">
            <div>
              <span class="coord-task-num">${this.esc(t.taskNumber)}</span>
              <h4 style="margin:6px 0 0; font-size:1.1rem; font-weight:900; color:#111827;">${this.esc(t.title)}</h4>
            </div>
            <span class="coord-status-badge st-${this.esc(t.status)}">${st.icon} ${st.label}</span>
          </div>
          <div style="font-size:0.84rem; color:#475569; display:flex; flex-wrap:wrap; gap:12px; margin-top:6px;">
            <span>🏷️ ${assignedInfo}</span>
            <span>📅 الإنشاء: ${this.formatDate(t.createdAt)}</span>
            <span>🔄 آخر تحديث: ${this.formatDate(t.updatedAt)}</span>
            ${t.completedAt ? `<span style="color:#047857; font-weight:800;">✅ تاريخ الإكمال: ${this.formatDate(t.completedAt)}</span>` : ''}
          </div>
          ${t.description ? `<div style="margin-top:10px; padding:10px; background:#FFFFFF; border:1px solid #E2E8F0; border-radius:8px; font-size:0.88rem; color:#1E293B; white-space:pre-wrap;"><b>الوصف:</b><br>${this.esc(t.description)}</div>` : ''}
        </div>

        <!-- Add Follow-Up Update Form (Never overwrites previous updates) -->
        <div style="background:#FFFFFF; border:1.5px solid #E2E8F0; border-radius:12px; padding:1rem;">
          <h4 style="margin:0 0 0.65rem; font-size:0.95rem; font-weight:900; color:#111827;">➕ إضافة تحديث متابعة أو تغيير الحالة</h4>
          <div class="coord-form-group">
            <label class="coord-form-label">الحالة الحالية / الجديدة</label>
            <div class="coord-status-selector" id="coord-followup-status-selector">
              <button type="button" class="coord-status-option st-SUSPENDED ${t.status === 'SUSPENDED' ? 'selected' : ''}" data-status="SUSPENDED">⏸️ معلقة</button>
              <button type="button" class="coord-status-option st-PROCESSING ${t.status === 'PROCESSING' ? 'selected' : ''}" data-status="PROCESSING">⚙️ جاري التنفيذ</button>
              <button type="button" class="coord-status-option st-COMPLETED ${t.status === 'COMPLETED' ? 'selected' : ''}" data-status="COMPLETED">✅ مكتملة</button>
            </div>
          </div>
          <div class="coord-form-group">
            <label class="coord-form-label" for="coord-followup-note-input">ملاحظة المتابعة والتقدم</label>
            <textarea id="coord-followup-note-input" class="coord-form-textarea" rows="3" placeholder="اكتب ما تم إنجازه أو آخر مستجدات المتابعة... (سيتم حفظها ضمن السجل التاريخي دون حذف الملاحظات السابقة)"></textarea>
          </div>
          <div style="display:flex; justify-content:flex-end;">
            <button type="button" class="coord-btn coord-btn-gold" id="coord-followup-submit-btn">💾 حفظ التحديث في السجل</button>
          </div>
        </div>

        <!-- Chronological Follow-Up History -->
        <div style="background:#FFFFFF; border:1px solid #E2E8F0; border-radius:12px; padding:1rem;">
          <h4 style="margin:0 0 0.75rem; font-size:0.95rem; font-weight:900; color:#111827;">📜 سجل المتابعة والتحديثات (${followUps.length})</h4>
          <div class="coord-timeline">
            ${followUps.length === 0
              ? '<div style="text-align:center; padding:1rem; color:#64748B;">لا توجد تحديثات متابعة بعد.</div>'
              : followUps.map(fu => {
                  const nMeta = this.getHubStatusMeta(fu.newStatus);
                  const transition = fu.previousStatus && fu.previousStatus !== fu.newStatus
                    ? `${this.esc(fu.previousStatusLabel || fu.previousStatus)} ← ${nMeta.label}`
                    : nMeta.label;
                  return `
                    <div class="coord-timeline-item st-${this.esc(fu.newStatus)}">
                      <div class="coord-timeline-head">
                        <span class="coord-status-badge st-${this.esc(fu.newStatus)}">${nMeta.icon} ${transition}</span>
                        <span style="font-size:0.75rem; color:#64748B; font-weight:700;">${this.formatDate(fu.createdAt)}</span>
                      </div>
                      ${fu.note ? `<div class="coord-timeline-note">${this.esc(fu.note)}</div>` : ''}
                      <div class="coord-timeline-author">بواسطة: ${this.esc(fu.updatedByName || 'المنسق')}</div>
                    </div>
                  `;
                }).join('')}
          </div>
        </div>
      </div>
    `;

    body.querySelectorAll('#coord-followup-status-selector .coord-status-option').forEach(btn => {
      btn.addEventListener('click', () => {
        this.followUpSelectedStatus = btn.dataset.status || t.status;
        body.querySelectorAll('#coord-followup-status-selector .coord-status-option').forEach(b => {
          b.classList.toggle('selected', b.dataset.status === this.followUpSelectedStatus);
        });
      });
    });

    document.getElementById('coord-followup-submit-btn')?.addEventListener('click', () => this.submitHubFollowUp(t.id));
  }

  static async submitHubFollowUp(taskId) {
    const btn = document.getElementById('coord-followup-submit-btn');
    const noteEl = document.getElementById('coord-followup-note-input');
    const note = noteEl ? noteEl.value.trim() : '';

    if (btn) { btn.disabled = true; btn.textContent = '⏳ جاري الحفظ...'; }

    try {
      const res = await ChatApi.addCoordinatorTaskFollowUp(taskId, {
        status: this.followUpSelectedStatus,
        note: note || null
      });
      if (res && res.success && res.data) {
        this.toast(res.message || 'تم حفظ تحديث المتابعة بنجاح.', 'success');
        this.renderHubTaskDetail(res.data);
        await this.refreshCurrentView();
      } else {
        this.toast(res?.message || 'تعذر حفظ التحديث.', 'error');
        if (btn) { btn.disabled = false; btn.textContent = '💾 حفظ التحديث في السجل'; }
      }
    } catch (err) {
      this.toast(err.message || 'خطأ في الاتصال بالخادم.', 'error');
      if (btn) { btn.disabled = false; btn.textContent = '💾 حفظ التحديث في السجل'; }
    }
  }

  static async refreshCurrentView() {
    if (this.currentView === 'hub') await this.loadHubSummary();
    else if (this.currentView === 'entities' && this.currentCategory) await this.loadEntities(this.currentCategory);
    else if (this.currentView === 'entity-tasks' && this.currentEntity) await this.loadEntityTasks(this.currentEntity.id);
    else if (this.currentView === 'ceo') await this.loadCeoOverview();
    else if (this.currentView === 'folder' && this.currentFolder) await this.loadFolderDetail(this.currentFolder.id);
  }

  /* ------------------------------------------------------------------------
     LEGACY CHAT TASKS ARCHIVE (Preserves existing TSK-* records & chat)
     ------------------------------------------------------------------------ */
  static async openLegacyTasksModal() {
    this.openModal('coord-modal-legacy-tasks');
    const tbody = document.getElementById('coord-legacy-tasks-body');
    if (!tbody) return;
    tbody.innerHTML = `<tr><td colspan="7" style="text-align:center; padding:2rem; color:#64748B;">جاري تحميل سجل مهام المحادثات...</td></tr>`;

    try {
      const res = await ChatApi.getCoordinationTasks({ page: 1, pageSize: 50 });
      const items = res?.data?.items || [];
      if (items.length === 0) {
        tbody.innerHTML = `<tr><td colspan="7" style="text-align:center; padding:2rem; color:#64748B;">لا توجد مهام محادثات سابقة.</td></tr>`;
        return;
      }
      tbody.innerHTML = items.map(t => {
        const sm = this.getLegacyStatusMeta(t.status);
        return `
          <tr style="border-bottom:1px solid #E2E8F0;">
            <td style="padding:10px 8px; font-weight:800; color:#0369A1; white-space:nowrap;">${this.esc(t.taskNumber)}</td>
            <td style="padding:10px 8px; font-weight:700;">${this.esc(t.employeeName)}</td>
            <td style="padding:10px 8px;">${this.esc(t.employeeDepartment || '—')}</td>
            <td style="padding:10px 8px; font-size:0.78rem; color:#64748B; white-space:nowrap;">${this.formatDate(t.submissionDate)}</td>
            <td style="padding:10px 8px; max-width:240px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">${this.esc(t.title || t.originalMessage)}</td>
            <td style="padding:10px 8px; white-space:nowrap;"><span style="background:${sm.bg}; color:${sm.color}; border:1px solid ${sm.border}; padding:3px 9px; border-radius:9999px; font-size:0.76rem; font-weight:800;">${sm.icon} ${sm.label}</span></td>
            <td style="padding:10px 8px; white-space:nowrap;"><button type="button" class="coord-btn coord-btn-outline" style="padding:4px 10px; font-size:0.78rem;" onclick="CoordinationApp.openTaskDetails(${t.id})">عرض</button></td>
          </tr>
        `;
      }).join('');
    } catch (err) {
      tbody.innerHTML = `<tr><td colspan="7" style="text-align:center; padding:2rem; color:#DC2626;">تعذر تحميل السجل.</td></tr>`;
    }
  }

  static async openTaskDetails(id) {
    this.activeLegacyTaskId = id;
    const content = document.getElementById('coord-modal-task-content');
    if (content) content.innerHTML = `<div style="text-align:center; padding:2rem; color:#64748B;">جاري التحميل...</div>`;
    this.openModal('coord-modal-task-details');

    try {
      const res = await ChatApi.getCoordinationTaskById(id);
      if (!res?.success || !res.data) {
        if (content) content.innerHTML = `<div style="text-align:center; color:#DC2626; padding:1.5rem;">${this.esc(res?.message || 'تعذر تحميل المهمة.')}</div>`;
        return;
      }
      const { task: t, history = [], conversationMessages: messages = [] } = res.data;
      const sm = this.getLegacyStatusMeta(t.status);
      content.innerHTML = `
        <div style="display:flex; flex-direction:column; gap:1rem;">
          <div style="background:#F8FAFC; border:1px solid #E2E8F0; border-radius:10px; padding:1rem; display:flex; justify-content:space-between; flex-wrap:wrap; gap:8px;">
            <div><div style="font-size:0.75rem; color:#64748B;">رقم المهمة</div><div style="font-weight:900; color:#0369A1;">${this.esc(t.taskNumber)}</div></div>
            <div><div style="font-size:0.75rem; color:#64748B;">الموظف</div><div style="font-weight:800;">${this.esc(t.employeeName)} (${this.esc(t.employeeDepartment)})</div></div>
            <div><div style="font-size:0.75rem; color:#64748B;">الحالة</div><span style="background:${sm.bg}; color:${sm.color}; border:1px solid ${sm.border}; padding:3px 10px; border-radius:9999px; font-weight:800; font-size:0.8rem;">${sm.icon} ${sm.label}</span></div>
          </div>
          <div style="background:#FFFFFF; border:1px solid #E2E8F0; border-radius:10px; padding:1rem;">
            <h4 style="margin:0 0 6px; font-size:0.9rem;">الرسالة الأصلية</h4>
            <div style="white-space:pre-wrap; font-size:0.88rem; color:#1E293B;">${this.esc(t.originalMessage)}</div>
          </div>
          <div style="background:#FFFFFF; border:1px solid #E2E8F0; border-radius:10px; padding:1rem;">
            <h4 style="margin:0 0 8px; font-size:0.9rem;">سجل التحديثات (${history.length})</h4>
            <div class="coord-timeline">
              ${history.map(h => `<div class="coord-timeline-item"><div class="coord-timeline-head"><b>${this.esc(h.newStatus)}</b><span style="font-size:0.74rem; color:#64748B;">${this.formatDate(h.timestamp)}</span></div>${h.note ? `<div class="coord-timeline-note">${this.esc(h.note)}</div>` : ''}<div class="coord-timeline-author">بواسطة: ${this.esc(h.changedByName || 'المنسق')}</div></div>`).join('') || '<div style="color:#64748B;">لا يوجد سجل.</div>'}
            </div>
          </div>
          <div style="background:#FFFFFF; border:1px solid #E2E8F0; border-radius:10px; padding:1rem;">
            <h4 style="margin:0 0 8px; font-size:0.9rem;">الرسائل المرتبطة (${messages.length})</h4>
            ${messages.map(m => `<div style="padding:6px 10px; margin-bottom:6px; background:#F8FAFC; border-radius:8px; font-size:0.84rem;"><b>${this.esc(m.senderName)}:</b> ${this.esc(m.messageText)}</div>`).join('') || '<div style="color:#64748B;">لا توجد رسائل.</div>'}
          </div>
        </div>
      `;
    } catch (err) {
      if (content) content.innerHTML = `<div style="text-align:center; color:#DC2626; padding:1.5rem;">خطأ في الاتصال بالخادم.</div>`;
    }
  }

  static closeTaskDetailsModal() {
    this.activeLegacyTaskId = null;
    this.closeModal('coord-modal-task-details');
  }

  /* ------------------------------------------------------------------------
     NOTIFICATIONS
     ------------------------------------------------------------------------ */
  static async openNotificationsModal() {
    this.openModal('coord-modal-notifications');
    const listEl = document.getElementById('coord-notifs-list');
    if (!listEl) return;
    listEl.innerHTML = `<div style="text-align:center; padding:1.5rem; color:#64748B;">جاري التحميل...</div>`;

    try {
      const res = await ChatApi.getCoordinationNotifications();
      const notifs = res?.data || [];
      if (notifs.length === 0) {
        listEl.innerHTML = `<div class="coord-empty-state"><div class="coord-empty-title">لا توجد إشعارات حالياً</div></div>`;
        return;
      }
      listEl.innerHTML = notifs.map(n => `
        <div style="background:${n.isRead ? '#F8FAFC' : '#F0F9FF'}; border:1px solid ${n.isRead ? '#E2E8F0' : '#BAE6FD'}; border-radius:10px; padding:10px 12px; cursor:pointer;" onclick="CoordinationApp.onNotificationClick(${n.taskId || 0}, ${n.id})">
          <div style="display:flex; justify-content:space-between; align-items:center; gap:8px;">
            <span style="font-weight:800; font-size:0.86rem; color:#0369A1;">${this.esc(n.title)}</span>
            <span style="font-size:0.72rem; color:#64748B;">${this.formatDate(n.createdAt)}</span>
          </div>
          <div style="font-size:0.82rem; color:#1E293B; margin-top:3px;">${this.esc(n.messagePreview)}</div>
        </div>
      `).join('');
    } catch (err) {
      listEl.innerHTML = `<div style="text-align:center; color:#DC2626;">تعذر تحميل الإشعارات.</div>`;
    }
  }

  static async markAllNotificationsRead() {
    await ChatApi.markCoordinationNotificationsRead();
    this.loadHubSummary();
    await this.openNotificationsModal();
  }

  static async onNotificationClick(taskId, notifId) {
    await ChatApi.markCoordinationNotificationsRead(notifId);
    this.closeModal('coord-modal-notifications');
    this.loadHubSummary();
    if (taskId > 0) this.openTaskDetails(taskId);
  }

  /* ------------------------------------------------------------------------
     SUPERVISION (الرقابة) — Strictly Read-Only Live Transaction History
     ------------------------------------------------------------------------ */
  static startSupervisionAutoRefresh() {
    this.stopSupervisionAutoRefresh();
    this.supAutoRefreshTimer = setInterval(() => {
      if (this.currentView !== 'supervision' || document.hidden) return;
      const root = document.getElementById('coordination-page-root');
      if (!root || root.style.display === 'none') return;
      this.loadSupervisionTransactions(false, true);
    }, 20000);
  }

  static stopSupervisionAutoRefresh() {
    if (this.supAutoRefreshTimer) {
      clearInterval(this.supAutoRefreshTimer);
      this.supAutoRefreshTimer = null;
    }
    if (this.supLiveDebounceTimer) {
      clearTimeout(this.supLiveDebounceTimer);
      this.supLiveDebounceTimer = null;
    }
  }

  static scheduleSupervisionLiveRefresh() {
    if (this.currentView === 'main-hub') {
      clearTimeout(this.supLiveDebounceTimer);
      this.supLiveDebounceTimer = setTimeout(() => this.loadMainHubStats(), 900);
      return;
    }
    if (this.currentView !== 'supervision') return;
    clearTimeout(this.supLiveDebounceTimer);
    this.supLiveDebounceTimer = setTimeout(() => {
      this.loadSupervisionTransactions(false, true);
    }, 800);
  }

  static clearSupervisionFilters() {
    ['coord-sup-search', 'coord-sup-ref', 'coord-sup-shipment', 'coord-sup-batch', 'coord-sup-material', 'coord-sup-date-from', 'coord-sup-date-to'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.value = '';
    });
    ['coord-sup-dept', 'coord-sup-type', 'coord-sup-status', 'coord-sup-employee', 'coord-sup-has-att'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.value = 'ALL';
    });
    const sortEl = document.getElementById('coord-sup-sort');
    if (sortEl) sortEl.value = 'newest';
    this.supPage = 1;
    this.loadSupervisionTransactions(false);
  }

  static async loadSupervisionTransactions(refreshDropdowns = false, silent = false) {
    const tbody = document.getElementById('coord-sup-tbody');
    if (!tbody || this.supIsLoading) return;
    this.supIsLoading = true;

    if (!silent) {
      tbody.innerHTML = '<tr><td colspan="12" style="text-align:center; padding:2.5rem; color:#64748B;">جاري تحميل العمليات من كافة الأقسام...</td></tr>';
    }

    try {
      const res = await ChatApi.getCoordinatorSupervisionTransactions({
        search: document.getElementById('coord-sup-search')?.value || '',
        department: document.getElementById('coord-sup-dept')?.value || 'ALL',
        transactionType: document.getElementById('coord-sup-type')?.value || 'ALL',
        status: document.getElementById('coord-sup-status')?.value || 'ALL',
        employee: document.getElementById('coord-sup-employee')?.value || 'ALL',
        hasAttachments: document.getElementById('coord-sup-has-att')?.value || 'ALL',
        referenceNumber: document.getElementById('coord-sup-ref')?.value || '',
        shipmentNumber: document.getElementById('coord-sup-shipment')?.value || '',
        batchNumber: document.getElementById('coord-sup-batch')?.value || '',
        material: document.getElementById('coord-sup-material')?.value || '',
        dateFrom: document.getElementById('coord-sup-date-from')?.value || '',
        dateTo: document.getElementById('coord-sup-date-to')?.value || '',
        page: this.supPage,
        pageSize: Number(document.getElementById('coord-sup-page-size')?.value || 25)
      });

      if (!res || !res.success || !res.data) {
        if (!silent) {
          tbody.innerHTML = `<tr><td colspan="12" style="text-align:center; padding:2rem; color:#DC2626;">${this.esc(res?.message || 'تعذر تحميل سجل العمليات.')}</td></tr>`;
        }
        return;
      }

      const d = res.data;
      this.supItems = Array.isArray(d.items) ? d.items : [];
      this.supPage = d.page || 1;
      this.supTotalPages = d.totalPages || 1;

      this.setText('coord-sup-kpi-overall', d.overallTotalCount ?? 0);
      this.setText('coord-sup-kpi-filtered', d.totalCount ?? 0);
      this.setText('coord-sup-kpi-with-att', d.withAttachmentsCount ?? 0);
      this.setText('coord-sup-kpi-without-att', d.withoutAttachmentsCount ?? 0);
      this.setText('coord-main-sup-total', d.overallTotalCount ?? 0);
      this.setText('coord-main-sup-att', d.withAttachmentsCount ?? 0);
      this.setText('coord-sup-last-sync', `آخر تحديث: ${new Date().toLocaleTimeString('ar-EG', { hour: '2-digit', minute: '2-digit', second: '2-digit' })}`);

      if (refreshDropdowns || !this.supFiltersLoaded) {
        this.populateSupervisionDropdowns(d);
        this.supFiltersLoaded = true;
      }

      this.setText('coord-sup-page-info', `صفحة ${this.supPage} من ${this.supTotalPages} (إجمالي النتائج: ${d.totalCount ?? 0})`);
      const prevBtn = document.getElementById('coord-sup-btn-prev');
      const nextBtn = document.getElementById('coord-sup-btn-next');
      if (prevBtn) prevBtn.disabled = this.supPage <= 1;
      if (nextBtn) nextBtn.disabled = this.supPage >= this.supTotalPages;

      this.renderSupervisionTable();
    } catch (err) {
      console.error('loadSupervisionTransactions error:', err);
      if (!silent) {
        tbody.innerHTML = '<tr><td colspan="12" style="text-align:center; padding:2rem; color:#DC2626;">حدث خطأ أثناء الاتصال بالخادم.</td></tr>';
      }
    } finally {
      this.supIsLoading = false;
    }
  }

  static populateSupervisionDropdowns(d) {
    const fill = (id, allLabel, items) => {
      const el = document.getElementById(id);
      if (!el) return;
      const cur = el.value || 'ALL';
      el.innerHTML = `<option value="ALL">${allLabel}</option>` +
        (items || []).map(x => `<option value="${this.esc(x.value)}">${this.esc(x.labelAr)} (${x.count})</option>`).join('');
      el.value = cur;
    };
    fill('coord-sup-dept', 'كل الأقسام', d.availableDepartments);
    fill('coord-sup-type', 'كل الأنواع', d.availableTransactionTypes);
    fill('coord-sup-status', 'كل الحالات', d.availableStatuses);
    const empEl = document.getElementById('coord-sup-employee');
    if (empEl) {
      const cur = empEl.value || 'ALL';
      empEl.innerHTML = '<option value="ALL">كل الموظفين</option>' +
        (d.availableEmployees || []).map(n => `<option value="${this.esc(n)}">${this.esc(n)}</option>`).join('');
      empEl.value = cur;
    }
  }

  static getSupervisionStatusBadge(status, statusAr) {
    const st = String(status || '').toUpperCase();
    let cls = 'neutral';
    if (['APPROVED', 'ACCEPTED', 'COMPLETED', 'CONFORMS', 'COMPLY', 'MEETS_REQUIREMENTS', 'FULLY_IMPORTED', 'PAID'].includes(st)) cls = 'ok';
    else if (['REJECTED', 'ALL_BATCHES_REJECTED', 'NON_CONFORMING', 'DOES_NOT_MEET'].includes(st)) cls = 'bad';
    else if (['PENDING', 'PENDING_INSPECTION', 'IN_PROGRESS', 'PROCESSING', 'SUSPENDED', 'INSPECTION_IN_PROGRESS', 'PARTIALLY_IMPORTED', 'AWAITING_INSPECTION', 'AWAITING_QOC_INSPECTION', 'AVAILABLE_FOR_IMPORT', 'LENT'].includes(st)) cls = 'warn';
    return `<span class="coord-tx-badge ${cls}">${this.esc(statusAr || status || '—')}</span>`;
  }

  static renderSupervisionTable() {
    const tbody = document.getElementById('coord-sup-tbody');
    if (!tbody) return;
    if (!this.supItems.length) {
      tbody.innerHTML = '<tr><td colspan="12" style="text-align:center; padding:2.5rem; color:#64748B;">لا توجد عمليات مطابقة لمعايير البحث الحالية.</td></tr>';
      return;
    }

    const sortMode = document.getElementById('coord-sup-sort')?.value || 'newest';
    const sorted = [...this.supItems];
    if (sortMode === 'oldest') sorted.sort((a, b) => new Date(a.createdAt) - new Date(b.createdAt));
    else if (sortMode === 'dept') sorted.sort((a, b) => String(a.departmentAr || '').localeCompare(String(b.departmentAr || ''), 'ar'));
    else if (sortMode === 'status') sorted.sort((a, b) => String(a.statusAr || '').localeCompare(String(b.statusAr || ''), 'ar'));
    else if (sortMode === 'qty_desc') sorted.sort((a, b) => (Number(b.quantity) || 0) - (Number(a.quantity) || 0));
    else sorted.sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt));

    tbody.innerHTML = sorted.map(it => {
      const qtyStr = it.quantity != null
        ? `${Number(it.quantity).toLocaleString('en-US', { maximumFractionDigits: 3 })} ${it.unit || ''}`.trim()
        : '—';
      const attBadge = it.attachmentsCount > 0
        ? `<span class="coord-tx-badge info">📎 ${it.attachmentsCount}</span>`
        : '<span style="color:#94A3B8; font-size:0.78rem;">0</span>';
      return `
        <tr data-sup-key="${this.esc(it.key)}" onclick="CoordinationApp.openSupervisionDrawer('${this.esc(it.key)}')">
          <td><span style="font-family:monospace; font-weight:800; color:#0F2A5C;">${this.esc(it.transactionId)}</span></td>
          <td><strong>${this.esc(it.transactionTypeAr)}</strong></td>
          <td><span class="coord-tx-badge info">${this.esc(it.departmentAr)}</span></td>
          <td>${this.esc(it.employee || '—')}</td>
          <td style="font-family:monospace; font-size:0.78rem;">${this.esc(it.referenceNumber || '—')}</td>
          <td style="font-family:monospace; font-size:0.78rem;">${this.esc(it.shipmentNumber || '—')}</td>
          <td style="font-family:monospace; font-size:0.78rem;">${this.esc(it.batchNumber || '—')}</td>
          <td style="max-width:185px; font-size:0.79rem;">${this.esc(it.materialOrProduct || '—')}</td>
          <td style="white-space:nowrap; font-weight:800;">${this.esc(qtyStr)}</td>
          <td>${this.getSupervisionStatusBadge(it.status, it.statusAr)}</td>
          <td style="white-space:nowrap; font-size:0.76rem; color:#475569;">${this.esc(this.formatDate(it.createdAt))}</td>
          <td style="text-align:center;">${attBadge}</td>
        </tr>
      `;
    }).join('');
  }

  static async openSupervisionDrawer(key) {
    const bd = document.getElementById('coord-sup-drawer-backdrop');
    const body = document.getElementById('coord-sup-drawer-body');
    if (!bd || !body) return;

    this.supActiveTxKey = key;
    bd.classList.add('open');
    document.body.classList.add('coord-modal-open');
    body.scrollTop = 0;
    body.innerHTML = '<div style="text-align:center; padding:2.5rem; color:#64748B;">جاري تحميل تفاصيل العملية والمرفقات...</div>';
    this.setText('coord-sup-drawer-id', '...');
    this.setText('coord-sup-drawer-title', 'جاري التحميل...');
    this.setText('coord-sup-drawer-subtitle', '');

    try {
      const res = await ChatApi.getCoordinatorSupervisionTransactionDetail(key);
      if (!res || !res.success || !res.data) {
        body.innerHTML = `<div style="text-align:center; padding:2rem; color:#DC2626;">${this.esc(res?.message || 'تعذر تحميل تفاصيل العملية.')}</div>`;
        return;
      }

      const tx = res.data;
      this.setText('coord-sup-drawer-id', tx.transactionId);
      this.setText('coord-sup-drawer-title', tx.transactionTypeAr);
      this.setText('coord-sup-drawer-subtitle', `${tx.departmentAr} • الموظف: ${tx.employee} • ${this.formatDate(tx.createdAt)}`);
      const stEl = document.getElementById('coord-sup-drawer-status');
      if (stEl) stEl.textContent = tx.statusAr || tx.status || '—';

      const baseFields = [
        { label: 'معرف العملية', value: tx.transactionId, isMonospace: true },
        { label: 'القسم', value: tx.departmentAr },
        { label: 'الموظف المسؤول', value: tx.employee },
        { label: 'نوع العملية', value: tx.transactionTypeAr },
        { label: 'الحالة الحالية', value: tx.statusAr },
        { label: 'تاريخ ووقت الإنشاء', value: this.formatDate(tx.createdAt) }
      ];
      if (tx.updatedAt) baseFields.push({ label: 'آخر تحديث', value: this.formatDate(tx.updatedAt) });

      const seen = new Set(baseFields.map(f => f.label));
      const allFields = [...baseFields];
      (tx.fields || []).forEach(f => {
        if (f && f.value && !seen.has(f.label)) {
          seen.add(f.label);
          allFields.push(f);
        }
      });

      const infoHtml = `
        <div class="coord-detail-section">
          <h4>📋 معلومات العملية</h4>
          <div class="coord-detail-grid">
            ${allFields.map(f => `
              <div class="coord-detail-item">
                <div class="coord-detail-label">${this.esc(f.label)}</div>
                <div class="coord-detail-val" ${f.isMonospace ? 'style="font-family:monospace;"' : ''}>${this.esc(f.value)}</div>
              </div>
            `).join('')}
          </div>
          ${tx.notes ? `<div style="margin-top:0.75rem; padding:0.7rem 0.9rem; background:#FFFBEB; border:1px solid #FCD34D; border-radius:9px; font-size:0.84rem; color:#78350F;"><b>ملاحظات:</b> ${this.esc(tx.notes)}</div>` : ''}
        </div>
      `;

      const atts = tx.attachments || [];
      const attHtml = atts.length === 0
        ? `
          <div class="coord-detail-section">
            <h4>📎 المرفقات (0)</h4>
            <div style="text-align:center; padding:1.4rem; background:#FFFFFF; border:1px dashed #CBD5E1; border-radius:10px; color:#64748B; font-weight:700;">
              لا توجد مرفقات لهذه العملية
            </div>
          </div>
        `
        : `
          <div class="coord-detail-section">
            <h4>📎 المرفقات (${atts.length})</h4>
            <div style="display:flex; flex-direction:column; gap:0.65rem;">
              ${atts.map((a, idx) => `
                <div class="coord-att-card">
                  <div style="min-width:0; flex:1;">
                    <div style="display:flex; align-items:center; gap:6px; flex-wrap:wrap;">
                      <span class="coord-tx-badge ${a.fileType === 'PDF' ? 'bad' : 'info'}">${this.esc(a.fileType)}</span>
                      <strong style="font-size:0.86rem; color:#0F172A; word-break:break-word;">${this.esc(a.fileName)}</strong>
                      ${!a.fileAvailable ? '<span class="coord-tx-badge warn">غير متاح على الخادم</span>' : ''}
                    </div>
                    <div style="font-size:0.75rem; color:#64748B; margin-top:4px; line-height:1.45;">
                      ${this.esc(a.sourceLabel)} • القسم: <b>${this.esc(a.departmentAr)}</b><br>
                      رُفع بواسطة: <b>${this.esc(a.uploadedBy)}</b> • ${this.esc(this.formatDate(a.uploadedAt))} • الحجم: <b>${this.esc(this.formatFileSize(a.fileSizeBytes))}</b>
                    </div>
                  </div>
                  <div style="display:flex; gap:6px; flex-wrap:wrap;">
                    ${a.isPreviewable
                      ? `<button type="button" class="coord-btn coord-btn-info" style="padding:0.4rem 0.8rem; font-size:0.78rem;" data-sup-att="preview" data-sup-idx="${idx}" ${!a.fileAvailable ? 'disabled' : ''}>👁️ عرض</button>`
                      : '<span class="coord-tx-badge neutral">معاينة غير مدعومة</span>'}
                    <button type="button" class="coord-btn coord-btn-success" style="padding:0.4rem 0.8rem; font-size:0.78rem;" data-sup-att="download" data-sup-idx="${idx}" ${!a.fileAvailable ? 'disabled' : ''}>⬇️ تحميل</button>
                  </div>
                </div>
              `).join('')}
            </div>
          </div>
        `;

      let relatedHtml = '';
      if (tx.relatedRecords && tx.relatedRecords.length > 0) {
        const groups = {};
        tx.relatedRecords.forEach(r => {
          const g = r.groupTitle || 'السجلات المرتبطة';
          if (!groups[g]) groups[g] = [];
          groups[g].push(r);
        });
        relatedHtml = Object.entries(groups).map(([title, list]) => `
          <div class="coord-detail-section">
            <h4>🔗 ${this.esc(title)} (${list.length})</h4>
            <div style="display:flex; flex-direction:column; gap:0.5rem;">
              ${list.map(r => `
                <div class="coord-rel-item">
                  <div style="min-width:0; flex:1;">
                    <div style="font-weight:800; color:#0F172A; font-size:0.85rem;">${this.esc(r.primaryLabel)}</div>
                    ${r.secondaryLabel ? `<div style="font-size:0.75rem; color:#475569; margin-top:2px;">${this.esc(r.secondaryLabel)}</div>` : ''}
                  </div>
                  <div style="display:flex; align-items:center; gap:6px; flex-wrap:wrap;">
                    ${r.quantity ? `<span class="coord-tx-badge info">${this.esc(r.quantity)}</span>` : ''}
                    ${r.status ? `<span class="coord-tx-badge neutral">${this.esc(r.status)}</span>` : ''}
                    ${r.transactionKey ? `<button type="button" class="coord-rel-link" data-sup-rel="${this.esc(r.transactionKey)}">عرض العملية ←</button>` : ''}
                  </div>
                </div>
              `).join('')}
            </div>
          </div>
        `).join('');
      }

      body.innerHTML = infoHtml + attHtml + relatedHtml;

      body.querySelectorAll('button[data-sup-rel]').forEach(btn => {
        btn.addEventListener('click', () => {
          const relKey = btn.getAttribute('data-sup-rel');
          if (relKey) this.openSupervisionDrawer(relKey);
        });
      });
      body.querySelectorAll('button[data-sup-att]').forEach(btn => {
        btn.addEventListener('click', () => {
          const action = btn.getAttribute('data-sup-att');
          const att = atts[Number(btn.getAttribute('data-sup-idx'))];
          if (!att) return;
          if (action === 'preview') this.openSupervisionPreview(att);
          else if (action === 'download') this.downloadSupervisionAttachment(att);
        });
      });
    } catch (err) {
      console.error('openSupervisionDrawer error:', err);
      body.innerHTML = '<div style="text-align:center; padding:2rem; color:#DC2626;">حدث خطأ أثناء تحميل تفاصيل العملية.</div>';
    }
  }

  static closeSupervisionDrawer() {
    document.getElementById('coord-sup-drawer-backdrop')?.classList.remove('open');
    this.supActiveTxKey = null;
    const stillOpen = Array.from(document.querySelectorAll('#coordination-page-root .coord-modal-backdrop'))
      .some(m => m.style.display === 'flex');
    if (!stillOpen) document.body.classList.remove('coord-modal-open');
  }

  static getAuthHeaders() {
    const token = localStorage.getItem('facestone_chat_jwt') || localStorage.getItem('facestone_token') || sessionStorage.getItem('facestone_chat_jwt') || sessionStorage.getItem('facestone_token');
    return token ? { Authorization: `Bearer ${token}` } : {};
  }

  static async openSupervisionPreview(att) {
    this.supActivePreviewAtt = att;
    this.setText('coord-sup-preview-title', `👁️ ${att.fileName || 'معاينة المرفق'}`);
    const body = document.getElementById('coord-sup-preview-body');
    if (body) body.innerHTML = '<div style="color:#CBD5E1; font-weight:700;">جاري تحميل الملف للمعاينة...</div>';
    this.openModal('coord-sup-preview-modal');

    try {
      const resp = await fetch(att.previewUrl, { headers: this.getAuthHeaders(), credentials: 'include' });
      if (!resp.ok) {
        if (body) body.innerHTML = '<div style="color:#FCA5A5; font-weight:700;">تعذر معاينة المرفق. يمكنك تحميل الملف الأصلي.</div>';
        return;
      }
      const blob = await resp.blob();
      if (this.supActivePreviewBlobUrl) URL.revokeObjectURL(this.supActivePreviewBlobUrl);
      const url = URL.createObjectURL(blob);
      this.supActivePreviewBlobUrl = url;

      if (att.fileType === 'PDF' || (blob.type || '').includes('pdf')) {
        body.innerHTML = `<iframe src="${url}" style="width:100%; height:70vh; border:none; border-radius:8px; background:#FFFFFF;"></iframe>`;
      } else {
        body.innerHTML = `<img src="${url}" alt="${this.esc(att.fileName)}" style="max-width:100%; max-height:70vh; border-radius:8px; object-fit:contain;">`;
      }
    } catch (err) {
      if (body) body.innerHTML = '<div style="color:#FCA5A5; font-weight:700;">خطأ أثناء تحميل المرفق.</div>';
    }
  }

  static closeSupervisionPreview() {
    this.closeModal('coord-sup-preview-modal');
    if (this.supActivePreviewBlobUrl) {
      URL.revokeObjectURL(this.supActivePreviewBlobUrl);
      this.supActivePreviewBlobUrl = null;
    }
    this.supActivePreviewAtt = null;
    const body = document.getElementById('coord-sup-preview-body');
    if (body) body.innerHTML = '';
  }

  static async downloadSupervisionAttachment(att) {
    try {
      const resp = await fetch(att.downloadUrl, { headers: this.getAuthHeaders(), credentials: 'include' });
      if (!resp.ok) {
        this.toast('تعذر تحميل الملف.', 'error');
        return;
      }
      const blob = await resp.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = att.fileName || 'attachment';
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (err) {
      this.toast('حدث خطأ أثناء تحميل الملف.', 'error');
    }
  }

  static formatFileSize(bytes) {
    const n = Number(bytes || 0);
    if (!n || n <= 0) return 'غير محدد';
    if (n < 1024) return `${n} B`;
    if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KB`;
    return `${(n / (1024 * 1024)).toFixed(2)} MB`;
  }

  /* ------------------------------------------------------------------------
     Modal & UI Helpers
     ------------------------------------------------------------------------ */
  static openModal(id) {
    const el = document.getElementById(id);
    if (!el) return;
    el.style.display = 'flex';
    const body = el.querySelector('.coord-modal-body');
    if (body) body.scrollTop = 0;
    document.body.classList.add('coord-modal-open');
  }

  static closeModal(id) {
    const el = document.getElementById(id);
    if (el) el.style.display = 'none';
    const stillOpen = Array.from(document.querySelectorAll('#coordination-page-root .coord-modal-backdrop'))
      .some(m => m.style.display === 'flex');
    if (!stillOpen) document.body.classList.remove('coord-modal-open');
  }

  static updateFilterPillState(selector, activeStatus) {
    document.querySelectorAll(`${selector} .coord-filter-pill`).forEach(btn => {
      btn.classList.toggle('active', (btn.dataset.status || 'ALL') === activeStatus);
    });
  }

  static getHubStatusMeta(status) {
    const s = (status || 'SUSPENDED').toUpperCase();
    if (s === 'PROCESSING') return { label: 'جاري التنفيذ', icon: '⚙️' };
    if (s === 'COMPLETED') return { label: 'مكتملة', icon: '✅' };
    return { label: 'معلقة', icon: '⏸️' };
  }

  static getLegacyStatusMeta(status) {
    const s = (status || 'PENDING').toUpperCase();
    if (s === 'IN_PROGRESS') return { label: 'جاري التنفيذ', icon: '⚙️', bg: '#F0F9FF', color: '#0369A1', border: '#BAE6FD' };
    if (s === 'COMPLETED') return { label: 'مكتملة', icon: '✅', bg: '#ECFDF5', color: '#047857', border: '#A7F3D0' };
    return { label: 'معلقة', icon: '⏸️', bg: '#FFFBEB', color: '#B45309', border: '#FDE68A' };
  }

  static getCategorySvg(cat, size = 24) {
    const s = `width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"`;
    switch (cat) {
      case 'COMPANY': return `<svg ${s}><rect x="4" y="2" width="16" height="20" rx="2"/><path d="M9 22v-4h6v4"/><path d="M8 6h.01M16 6h.01M12 6h.01M12 10h.01M16 10h.01M8 10h.01M8 14h.01M16 14h.01M12 14h.01"/></svg>`;
      case 'FACTORY': return `<svg ${s}><path d="M2 20a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V8l-7 5V8l-7 5V4a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2Z"/><path d="M17 18h1M12 18h1M7 18h1"/></svg>`;
      case 'SUPPLIERS': return `<svg ${s}><rect x="1" y="3" width="15" height="13"/><polygon points="16 8 20 8 23 11 23 16 16 16 16 8"/><circle cx="5.5" cy="18.5" r="2.5"/><circle cx="18.5" cy="18.5" r="2.5"/></svg>`;
      case 'CEO': return `<svg ${s}><path d="M12 2l3 7h7l-5.5 4.2L18.5 21 12 16.8 5.5 21l2-7.8L2 9h7z"/></svg>`;
      case 'CLIENTS': return `<svg ${s}><path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>`;
      default: return '📋';
    }
  }

  static getInitials(nameAr, nameEn) {
    const src = (nameAr || nameEn || '').trim();
    if (!src) return '؟';
    const parts = src.split(/\s+/);
    return parts.length >= 2 ? (parts[0][0] + parts[1][0]).toUpperCase() : src.slice(0, 2).toUpperCase();
  }

  static toast(message, type = 'info') {
    const box = document.getElementById('coord-toast-container');
    if (!box) return;
    const div = document.createElement('div');
    div.className = `coord-toast ${type}`;
    div.innerHTML = `<span>${type === 'success' ? '✅' : type === 'error' ? '⚠️' : 'ℹ️'}</span><span>${this.esc(message)}</span>`;
    box.appendChild(div);
    setTimeout(() => div.remove(), 3600);
  }

  static setText(id, val) {
    const el = document.getElementById(id);
    if (el) el.textContent = String(val ?? '');
  }

  static formatDate(dtStr) {
    if (!dtStr) return '—';
    try {
      const d = new Date(dtStr);
      return d.toLocaleDateString('ar-EG', { year: 'numeric', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
    } catch { return dtStr; }
  }

  static formatDateShort(dtStr) {
    if (!dtStr) return '—';
    try {
      const d = new Date(dtStr);
      return d.toLocaleDateString('ar-EG', { year: 'numeric', month: 'short', day: 'numeric' });
    } catch { return dtStr; }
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
    let t = null;
    return (...args) => { clearTimeout(t); t = setTimeout(() => fn(...args), ms); };
  }
}

window.CoordinationApp = CoordinationApp;
