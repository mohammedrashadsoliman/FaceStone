/**
 * FaceStone Coordination Department (إدارة التنسيق والمتابعة)
 * Coordinates tasks submitted by employees through the chat system.
 */
class CoordinationApp {
  static isInitialized = false;
  static activeTaskId = null;
  static currentPage = 1;
  static pageSize = 15;
  static totalCount = 0;
  static totalPages = 1;

  static filters = {
    status: 'ALL',
    department: 'ALL',
    search: '',
    fromDate: '',
    toDate: ''
  };

  static init() {
    if (this.isInitialized) return;
    this.isInitialized = true;

    this.bindEvents();
    this.setupSignalR();
    this.loadDashboard();
    this.loadTasks();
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
    // Search input with debounce
    const searchInput = document.getElementById('coord-filter-search');
    if (searchInput) {
      let timer = null;
      searchInput.addEventListener('input', (e) => {
        clearTimeout(timer);
        timer = setTimeout(() => {
          this.filters.search = e.target.value.trim();
          this.currentPage = 1;
          this.loadTasks();
        }, 350);
      });
    }

    // Status filter
    const statusSelect = document.getElementById('coord-filter-status');
    if (statusSelect) {
      statusSelect.addEventListener('change', (e) => {
        this.filters.status = e.target.value;
        this.currentPage = 1;
        this.loadTasks();
      });
    }

    // Department filter
    const deptSelect = document.getElementById('coord-filter-department');
    if (deptSelect) {
      deptSelect.addEventListener('change', (e) => {
        this.filters.department = e.target.value;
        this.currentPage = 1;
        this.loadTasks();
      });
    }

    // Date filters
    const fromInput = document.getElementById('coord-filter-from');
    if (fromInput) {
      fromInput.addEventListener('change', (e) => {
        this.filters.fromDate = e.target.value;
        this.currentPage = 1;
        this.loadTasks();
      });
    }

    const toInput = document.getElementById('coord-filter-to');
    if (toInput) {
      toInput.addEventListener('change', (e) => {
        this.filters.toDate = e.target.value;
        this.currentPage = 1;
        this.loadTasks();
      });
    }

    // Refresh button
    const refreshBtn = document.getElementById('coord-btn-refresh');
    if (refreshBtn) {
      refreshBtn.addEventListener('click', () => {
        this.loadDashboard();
        this.loadTasks();
      });
    }

    // Reset filters
    const resetBtn = document.getElementById('coord-btn-reset');
    if (resetBtn) {
      resetBtn.addEventListener('click', () => {
        this.resetFilters();
      });
    }

    // Back to departments
    const backBtn = document.getElementById('coordination-back-to-departments-btn');
    if (backBtn) {
      backBtn.addEventListener('click', () => {
        if (window.ChatApp) {
          ChatApp.showView('departments');
        }
      });
    }

    // Notifications toggle
    const notifBtn = document.getElementById('coord-btn-notifications');
    if (notifBtn) {
      notifBtn.addEventListener('click', () => {
        this.toggleNotificationsModal();
      });
    }
  }

  static setupSignalR() {
    if (!window.realTimeChat || !window.realTimeChat.hubConnection) {
      setTimeout(() => this.setupSignalR(), 1000);
      return;
    }

    const conn = window.realTimeChat.hubConnection;

    conn.on('OnNewCoordinationTask', (task) => {
      this.handleNewTaskReceived(task);
    });

    conn.on('OnCoordinationTaskUpdated', (task) => {
      this.handleTaskUpdated(task);
    });

    conn.on('OnCoordinationNotification', (notif) => {
      this.handleNotificationReceived(notif);
    });

    conn.on('OnNewMessage', (msg) => {
      if (this.activeTaskId && msg.coordinationTaskId === this.activeTaskId) {
        this.appendMessageToActiveTask(msg);
      }
    });
  }

  static resetFilters() {
    this.filters = {
      status: 'ALL',
      department: 'ALL',
      search: '',
      fromDate: '',
      toDate: ''
    };

    const sIn = document.getElementById('coord-filter-search');
    if (sIn) sIn.value = '';
    const stIn = document.getElementById('coord-filter-status');
    if (stIn) stIn.value = 'ALL';
    const dIn = document.getElementById('coord-filter-department');
    if (dIn) dIn.value = 'ALL';
    const fIn = document.getElementById('coord-filter-from');
    if (fIn) fIn.value = '';
    const tIn = document.getElementById('coord-filter-to');
    if (tIn) tIn.value = '';

    this.currentPage = 1;
    this.loadTasks();
  }

  /* ------------------------------------------------------------------------
     Dashboard Statistics
     ------------------------------------------------------------------------ */
  static async loadDashboard() {
    try {
      const res = await ChatApi.getCoordinationDashboard();
      if (res && res.success && res.data) {
        const d = res.data;
        const totalEl = document.getElementById('coord-stat-total');
        if (totalEl) totalEl.textContent = d.totalTasks ?? 0;

        const pendingEl = document.getElementById('coord-stat-pending');
        if (pendingEl) pendingEl.textContent = d.pendingTasks ?? 0;

        const inProgEl = document.getElementById('coord-stat-inprogress');
        if (inProgEl) inProgEl.textContent = d.inProgressTasks ?? 0;

        const compEl = document.getElementById('coord-stat-completed');
        if (compEl) compEl.textContent = d.completedTasks ?? 0;

        const notifBadge = document.getElementById('coord-notif-badge');
        if (notifBadge) {
          const count = d.unreadNotificationsCount || 0;
          if (count > 0) {
            notifBadge.style.display = 'inline-flex';
            notifBadge.textContent = count > 99 ? '99+' : count;
          } else {
            notifBadge.style.display = 'none';
          }
        }
      }
    } catch (e) {
      console.warn('loadDashboard error:', e);
    }
  }

  /* ------------------------------------------------------------------------
     Tasks List Loading & Rendering
     ------------------------------------------------------------------------ */
  static async loadTasks() {
    const tbody = document.getElementById('coord-tasks-table-body');
    if (!tbody) return;

    tbody.innerHTML = `
      <tr>
        <td colspan="7" style="text-align: center; padding: 2.5rem; color: #64748B;">
          <div style="display: flex; align-items: center; justify-content: center; gap: 8px;">
            <span class="live-dot-pulse"></span>
            <span>جاري تحميل قائمة المهام...</span>
          </div>
        </td>
      </tr>
    `;

    try {
      const res = await ChatApi.getCoordinationTasks({
        status: this.filters.status,
        department: this.filters.department,
        search: this.filters.search,
        fromDate: this.filters.fromDate,
        toDate: this.filters.toDate,
        page: this.currentPage,
        pageSize: this.pageSize
      });

      if (res && res.success && res.data) {
        const items = res.data.items || [];
        this.totalCount = res.data.totalCount || 0;
        this.totalPages = res.data.totalPages || 1;

        if (items.length === 0) {
          tbody.innerHTML = `
            <tr>
              <td colspan="7" style="text-align: center; padding: 3rem; color: #64748B;">
                <div style="font-size: 2.2rem; margin-bottom: 0.5rem;">📭</div>
                <div style="font-weight: 700; font-size: 1rem; color: #334155;">لا توجد مهام مطابقة للبحث أو التصفية</div>
                <div style="font-size: 0.85rem; margin-top: 0.25rem;">أي رسالة جديدة من الموظفين ستظهر هنا تلقائياً كمهام معلقة.</div>
              </td>
            </tr>
          `;
          this.renderPagination();
          return;
        }

        tbody.innerHTML = items.map(t => this.renderTaskRow(t)).join('');
        this.renderPagination();
      } else {
        tbody.innerHTML = `
          <tr>
            <td colspan="7" style="text-align: center; padding: 2rem; color: #EF4444;">
              فشل تحميل المهام: ${this.escape(res?.message || 'خطأ في الاتصال')}
            </td>
          </tr>
        `;
      }
    } catch (e) {
      console.error('loadTasks error:', e);
      tbody.innerHTML = `
        <tr>
          <td colspan="7" style="text-align: center; padding: 2rem; color: #EF4444;">
            تعذر الاتصال بالخادم لتحميل المهام.
          </td>
        </tr>
      `;
    }
  }

  static renderTaskRow(task) {
    const statusMeta = this.getStatusMeta(task.status);
    const dateFormatted = this.formatDate(task.submissionDate);

    return `
      <tr style="border-bottom: 1px solid #E2E8F0; transition: background 0.2s;" onmouseover="this.style.background='#F8FAFC'" onmouseout="this.style.background='transparent'">
        <td style="padding: 1rem 0.75rem; font-weight: 800; color: #0284C7; white-space: nowrap;">
          ${this.escape(task.taskNumber)}
        </td>
        <td style="padding: 1rem 0.75rem;">
          <div style="font-weight: 700; color: #0F172A;">${this.escape(task.employeeName)}</div>
        </td>
        <td style="padding: 1rem 0.75rem;">
          <span style="background: #F1F5F9; color: #475569; padding: 3px 8px; border-radius: 6px; font-size: 0.8rem; font-weight: 700;">
            ${this.escape(task.employeeDepartment || 'الموظفين')}
          </span>
        </td>
        <td style="padding: 1rem 0.75rem; font-size: 0.82rem; color: #64748B; white-space: nowrap;">
          ${dateFormatted}
        </td>
        <td style="padding: 1rem 0.75rem; max-width: 280px;">
          <div style="font-weight: 600; color: #1E293B; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;" title="${this.escape(task.originalMessage)}">
            ${this.escape(task.title || task.originalMessage)}
          </div>
          ${task.lastNote ? `<div style="font-size: 0.75rem; color: #0284C7; margin-top: 2px;">💬 ${this.escape(task.lastNote)}</div>` : ''}
        </td>
        <td style="padding: 1rem 0.75rem; white-space: nowrap;">
          <span style="display: inline-flex; align-items: center; gap: 5px; background: ${statusMeta.bg}; color: ${statusMeta.color}; padding: 4px 10px; border-radius: 9999px; font-size: 0.8rem; font-weight: 800; border: 1px solid ${statusMeta.border};">
            <span>${statusMeta.icon}</span>
            <span>${statusMeta.label}</span>
          </span>
        </td>
        <td style="padding: 1rem 0.75rem; text-align: left; white-space: nowrap;">
          <button type="button" class="coord-btn-action" onclick="CoordinationApp.openTaskDetails(${task.id})" style="background: #0284C7; color: #FFFFFF; border: none; padding: 6px 14px; border-radius: 6px; font-weight: 700; cursor: pointer; font-size: 0.82rem; transition: background 0.2s;">
            🔍 معالجة والتفاصيل
          </button>
        </td>
      </tr>
    `;
  }

  static renderPagination() {
    const container = document.getElementById('coord-pagination-container');
    if (!container) return;

    if (this.totalPages <= 1) {
      container.innerHTML = `<span style="color: #64748B; font-size: 0.85rem;">إجمالي المهام: ${this.totalCount}</span>`;
      return;
    }

    container.innerHTML = `
      <div style="display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 10px; padding: 0.75rem 0;">
        <span style="color: #64748B; font-size: 0.85rem;">صفحة ${this.currentPage} من ${this.totalPages} (إجمالي ${this.totalCount} مهمة)</span>
        <div style="display: flex; gap: 6px;">
          <button type="button" class="coord-btn-page" ${this.currentPage <= 1 ? 'disabled style="opacity: 0.5; cursor: not-allowed;"' : ''} onclick="CoordinationApp.changePage(${this.currentPage - 1})" style="padding: 5px 12px; border: 1px solid #CBD5E1; border-radius: 6px; background: #FFF; font-weight: 700; cursor: pointer;">السابق</button>
          <button type="button" class="coord-btn-page" ${this.currentPage >= this.totalPages ? 'disabled style="opacity: 0.5; cursor: not-allowed;"' : ''} onclick="CoordinationApp.changePage(${this.currentPage + 1})" style="padding: 5px 12px; border: 1px solid #CBD5E1; border-radius: 6px; background: #FFF; font-weight: 700; cursor: pointer;">التالي</button>
        </div>
      </div>
    `;
  }

  static changePage(page) {
    if (page < 1 || page > this.totalPages) return;
    this.currentPage = page;
    this.loadTasks();
  }

  /* ------------------------------------------------------------------------
     Task Details & Actions Modal
     ------------------------------------------------------------------------ */
  static async openTaskDetails(id) {
    this.activeTaskId = id;
    const modal = document.getElementById('coord-modal-task-details');
    if (!modal) return;

    modal.style.display = 'flex';
    const content = document.getElementById('coord-modal-task-content');
    if (content) {
      content.innerHTML = `
        <div style="text-align: center; padding: 3rem; color: #64748B;">
          <div class="live-dot-pulse" style="margin-bottom: 0.5rem;"></div>
          <span>جاري تحميل تفاصيل المهمة وسجل المحادثة...</span>
        </div>
      `;
    }

    try {
      const res = await ChatApi.getCoordinationTaskById(id);
      if (res && res.success && res.data) {
        this.renderTaskDetailsModal(res.data);
      } else {
        if (content) {
          content.innerHTML = `<div style="padding: 2rem; color: #EF4444; text-align: center;">${this.escape(res?.message || 'تعذر تحميل بيانات المهمة.')}</div>`;
        }
      }
    } catch (e) {
      console.error('openTaskDetails error:', e);
      if (content) {
        content.innerHTML = `<div style="padding: 2rem; color: #EF4444; text-align: center;">خطأ في الاتصال بالخادم.</div>`;
      }
    }
  }

  static closeTaskDetailsModal() {
    this.activeTaskId = null;
    const modal = document.getElementById('coord-modal-task-details');
    if (modal) modal.style.display = 'none';
  }

  static renderTaskDetailsModal(data) {
    const content = document.getElementById('coord-modal-task-content');
    if (!content) return;

    const t = data.task;
    const history = data.history || [];
    const messages = data.conversationMessages || [];
    const statusMeta = this.getStatusMeta(t.status);

    content.innerHTML = `
      <div style="display: flex; flex-direction: column; gap: 1.25rem;">
        
        <!-- Task Header Banner -->
        <div style="background: #F8FAFC; border: 1px solid #E2E8F0; border-radius: 10px; padding: 1rem 1.25rem; display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px;">
          <div>
            <div style="font-size: 0.8rem; color: #64748B; font-weight: 700;">رقم المهمة المرجعي:</div>
            <div style="font-size: 1.3rem; font-weight: 900; color: #0284C7;">${this.escape(t.taskNumber)}</div>
          </div>
          <div>
            <div style="font-size: 0.8rem; color: #64748B; font-weight: 700;">الموظف مقدم الطلب:</div>
            <div style="font-size: 1rem; font-weight: 800; color: #0F172A;">${this.escape(t.employeeName)} (${this.escape(t.employeeDepartment)})</div>
          </div>
          <div>
            <div style="font-size: 0.8rem; color: #64748B; font-weight: 700;">تاريخ التقديم:</div>
            <div style="font-size: 0.88rem; font-weight: 700; color: #334155;">${this.formatDate(t.submissionDate)}</div>
          </div>
          <div>
            <div style="font-size: 0.8rem; color: #64748B; font-weight: 700; margin-bottom: 4px;">الحالة الراهنة:</div>
            <span style="display: inline-flex; align-items: center; gap: 5px; background: ${statusMeta.bg}; color: ${statusMeta.color}; padding: 4px 12px; border-radius: 9999px; font-size: 0.85rem; font-weight: 800; border: 1px solid ${statusMeta.border};">
              <span>${statusMeta.icon}</span>
              <span>${statusMeta.label}</span>
            </span>
          </div>
        </div>

        <!-- Original Message Content Card -->
        <div style="background: #FFFFFF; border: 1px solid #CBD5E1; border-radius: 10px; padding: 1.25rem;">
          <h4 style="margin: 0 0 0.5rem; font-size: 0.95rem; font-weight: 800; color: #0F172A;">📝 نص الرسالة / الطلب الأصلي:</h4>
          <div style="background: #F1F5F9; border-radius: 8px; padding: 1rem; font-size: 0.95rem; color: #1E293B; line-height: 1.6; white-space: pre-wrap;">${this.escape(t.originalMessage)}</div>
        </div>

        <!-- Task Status Transitions (The 3 States) -->
        <div style="background: #FFFFFF; border: 1px solid #CBD5E1; border-radius: 10px; padding: 1.25rem;">
          <h4 style="margin: 0 0 0.75rem; font-size: 0.95rem; font-weight: 800; color: #0F172A;">⚡ تغيير حالة المهمة:</h4>
          <div style="display: flex; gap: 10px; flex-wrap: wrap;">
            
            <button type="button" class="coord-status-btn" onclick="CoordinationApp.handleStatusChangeClick('PENDING')" style="flex: 1; min-width: 140px; padding: 0.75rem; border-radius: 8px; border: 2px solid #F59E0B; background: ${t.status === 'PENDING' ? '#FEF3C7' : '#FFFFFF'}; color: #D97706; font-weight: 800; cursor: pointer; transition: all 0.2s;">
              ⏳ قيد الانتظار (Pending)
            </button>

            <button type="button" class="coord-status-btn" onclick="CoordinationApp.handleStatusChangeClick('IN_PROGRESS')" style="flex: 1; min-width: 140px; padding: 0.75rem; border-radius: 8px; border: 2px solid #0284C7; background: ${t.status === 'IN_PROGRESS' ? '#E0F2FE' : '#FFFFFF'}; color: #0284C7; font-weight: 800; cursor: pointer; transition: all 0.2s;">
              ⚙️ جاري العمل (In Progress)
            </button>

            <button type="button" class="coord-status-btn" onclick="CoordinationApp.handleStatusChangeClick('COMPLETED')" style="flex: 1; min-width: 140px; padding: 0.75rem; border-radius: 8px; border: 2px solid #10B981; background: ${t.status === 'COMPLETED' ? '#D1FAE5' : '#FFFFFF'}; color: #059669; font-weight: 800; cursor: pointer; transition: all 0.2s;">
              ✅ تم الانتهاء (Completed)
            </button>
          </div>
          <div style="font-size: 0.78rem; color: #64748B; margin-top: 8px;">
            * عند التغيير إلى <b>"تم الانتهاء"</b>، سيتم إرسال الرسالة الآلية <b>"تم الانتهاء من المهمة"</b> تلقائياً إلى محادثة الموظف دون تكرار.
          </div>
        </div>

        <!-- Coordinator Note Composer -->
        <div style="background: #FFFFFF; border: 1px solid #CBD5E1; border-radius: 10px; padding: 1.25rem;">
          <h4 style="margin: 0 0 0.5rem; font-size: 0.95rem; font-weight: 800; color: #0F172A;">💬 إضافة ملاحظة أو رد مباشر للموظف:</h4>
          <p style="font-size: 0.8rem; color: #64748B; margin: 0 0 0.75rem;">الملاحظة ستظهر في سجل المهمة وسيتم إرسالها فوراً كرسالة في محادثة الموظف.</p>
          <div style="display: flex; gap: 8px; flex-direction: column;">
            <textarea id="coord-note-input" class="fs-input" rows="3" placeholder="اكتب الملاحظة أو الرد هنا..." style="width: 100%; border: 1px solid #CBD5E1; border-radius: 8px; padding: 0.75rem; font-family: inherit; font-size: 0.9rem; resize: vertical;"></textarea>
            <div style="display: flex; justify-content: flex-end;">
              <button type="button" onclick="CoordinationApp.submitTaskNote()" style="background: #0284C7; color: #FFFFFF; border: none; padding: 0.65rem 1.5rem; border-radius: 8px; font-weight: 800; cursor: pointer; font-size: 0.85rem;">
                إرسال إلى محادثة الموظف 🚀
              </button>
            </div>
          </div>
        </div>

        <!-- Conversation History & History Trail Tabs -->
        <div style="background: #FFFFFF; border: 1px solid #CBD5E1; border-radius: 10px; padding: 1.25rem;">
          <div style="display: flex; gap: 10px; border-bottom: 2px solid #E2E8F0; padding-bottom: 0.5rem; margin-bottom: 1rem;">
            <button type="button" id="coord-tab-btn-chat" onclick="CoordinationApp.switchModalTab('chat')" style="border: none; background: transparent; font-weight: 800; font-size: 0.9rem; color: #0284C7; cursor: pointer; padding: 4px 8px; border-bottom: 2px solid #0284C7;">
              💬 محادثة الموظف (${messages.length})
            </button>
            <button type="button" id="coord-tab-btn-history" onclick="CoordinationApp.switchModalTab('history')" style="border: none; background: transparent; font-weight: 800; font-size: 0.9rem; color: #64748B; cursor: pointer; padding: 4px 8px;">
              📜 سجل التحولات والإجراءات (${history.length})
            </button>
          </div>

          <!-- Tab Content: Chat -->
          <div id="coord-tab-chat" style="display: block;">
            <div id="coord-modal-chat-messages" style="display: flex; flex-direction: column; gap: 8px; max-height: 280px; overflow-y: auto; padding: 0.5rem; background: #F8FAFC; border-radius: 8px; border: 1px solid #E2E8F0;">
              ${messages.length === 0 ? '<div style="text-align: center; color: #64748B; padding: 1.5rem;">لا توجد رسائل سابقة.</div>' : messages.map(m => this.renderModalChatMessage(m)).join('')}
            </div>
          </div>

          <!-- Tab Content: History -->
          <div id="coord-tab-history" style="display: none;">
            <div style="display: flex; flex-direction: column; gap: 8px; max-height: 280px; overflow-y: auto;">
              ${history.length === 0 ? '<div style="text-align: center; color: #64748B; padding: 1.5rem;">لا توجد سجلات بعد.</div>' : history.map(h => this.renderHistoryItem(h)).join('')}
            </div>
          </div>
        </div>

      </div>
    `;
  }

  static switchModalTab(tab) {
    const chatTab = document.getElementById('coord-tab-chat');
    const histTab = document.getElementById('coord-tab-history');
    const chatBtn = document.getElementById('coord-tab-btn-chat');
    const histBtn = document.getElementById('coord-tab-btn-history');

    if (tab === 'chat') {
      if (chatTab) chatTab.style.display = 'block';
      if (histTab) histTab.style.display = 'none';
      if (chatBtn) {
        chatBtn.style.color = '#0284C7';
        chatBtn.style.borderBottom = '2px solid #0284C7';
      }
      if (histBtn) {
        histBtn.style.color = '#64748B';
        histBtn.style.borderBottom = 'none';
      }
    } else {
      if (chatTab) chatTab.style.display = 'none';
      if (histTab) histTab.style.display = 'block';
      if (chatBtn) {
        chatBtn.style.color = '#64748B';
        chatBtn.style.borderBottom = 'none';
      }
      if (histBtn) {
        histBtn.style.color = '#0284C7';
        histBtn.style.borderBottom = '2px solid #0284C7';
      }
    }
  }

  static renderModalChatMessage(m) {
    const isFromMe = m.senderRole === 'COORDINATOR' || m.senderRole === 'Coordinator' || m.senderRole === 'IT' || m.senderRole === 'CEO';
    const timeFormatted = this.formatTimeSnippet(m.sentAt);

    return `
      <div style="display: flex; flex-direction: column; align-items: ${isFromMe ? 'flex-start' : 'flex-end'};">
        <div style="max-width: 80%; background: ${isFromMe ? '#0284C7' : '#FFFFFF'}; color: ${isFromMe ? '#FFFFFF' : '#1E293B'}; border: 1px solid ${isFromMe ? '#0284C7' : '#CBD5E1'}; border-radius: 8px; padding: 8px 12px; font-size: 0.88rem; box-shadow: 0 1px 2px rgba(0,0,0,0.05);">
          <div style="font-size: 0.75rem; font-weight: 700; margin-bottom: 2px; color: ${isFromMe ? '#E0F2FE' : '#64748B'};">
            ${this.escape(m.senderName)}
          </div>
          <div>${this.escape(m.messageText)}</div>
          <div style="font-size: 0.7rem; text-align: left; margin-top: 4px; color: ${isFromMe ? '#BAE6FD' : '#94A3B8'};">
            ${timeFormatted}
          </div>
        </div>
      </div>
    `;
  }

  static renderHistoryItem(h) {
    const meta = this.getStatusMeta(h.newStatus);
    const dateFormatted = this.formatDate(h.timestamp);

    return `
      <div style="background: #F8FAFC; border: 1px solid #E2E8F0; border-radius: 8px; padding: 8px 12px; display: flex; flex-direction: column; gap: 4px;">
        <div style="display: flex; justify-content: space-between; align-items: center;">
          <span style="font-weight: 800; font-size: 0.85rem; color: ${meta.color};">
            ${meta.icon} ${meta.label}
          </span>
          <span style="font-size: 0.75rem; color: #64748B;">${dateFormatted}</span>
        </div>
        <div style="font-size: 0.8rem; color: #334155;">
          بواسطة: <b>${this.escape(h.changedByName || 'المنسق')}</b>
        </div>
        ${h.note ? `<div style="font-size: 0.82rem; color: #0284C7; background: #FFF; padding: 4px 8px; border-radius: 4px; border: 1px solid #E2E8F0; margin-top: 2px;">💬 ${this.escape(h.note)}</div>` : ''}
      </div>
    `;
  }

  /* ------------------------------------------------------------------------
     Status Changes & Notes Actions
     ------------------------------------------------------------------------ */
  static async handleStatusChangeClick(targetStatus) {
    if (!this.activeTaskId) return;

    let note = null;

    if (targetStatus === 'IN_PROGRESS') {
      note = prompt('يمكنك إضافة ملاحظة للموظف مع بدء العمل (اختياري):', '');
      if (note === null) return; // User cancelled prompt
    } else if (targetStatus === 'COMPLETED') {
      const confirmDone = confirm('هل أنت متأكد من اكتمال المهمة؟ سيتم إرسال الرسالة الآلية "تم الانتهاء من المهمة" للموظف.');
      if (!confirmDone) return;
    }

    try {
      const res = await ChatApi.updateCoordinationTaskStatus(this.activeTaskId, targetStatus, note);
      if (res && res.success) {
        if (window.ChatApp) {
          ChatApp.showToast('تم تحديث حالة المهمة بنجاح.');
        }
        // Refresh details modal and background list
        await this.openTaskDetails(this.activeTaskId);
        this.loadDashboard();
        this.loadTasks();
      } else {
        alert(res?.message || 'فشل تحديث حالة المهمة.');
      }
    } catch (e) {
      console.error('handleStatusChangeClick error:', e);
      alert('خطأ في الاتصال بالخادم.');
    }
  }

  static async submitTaskNote() {
    if (!this.activeTaskId) return;
    const input = document.getElementById('coord-note-input');
    const note = input ? input.value.trim() : '';

    if (!note) {
      alert('يرجى كتابة نص الملاحظة.');
      return;
    }

    try {
      const res = await ChatApi.addCoordinationTaskNote(this.activeTaskId, note);
      if (res && res.success) {
        if (input) input.value = '';
        if (window.ChatApp) {
          ChatApp.showToast('تم إرسال الملاحظة إلى محادثة الموظف بنجاح.');
        }
        // Refresh details modal
        await this.openTaskDetails(this.activeTaskId);
        this.loadTasks();
      } else {
        alert(res?.message || 'فشل إرسال الملاحظة.');
      }
    } catch (e) {
      console.error('submitTaskNote error:', e);
      alert('خطأ في الاتصال بالخادم.');
    }
  }

  /* ------------------------------------------------------------------------
     Notifications Modal / Popover
     ------------------------------------------------------------------------ */
  static async toggleNotificationsModal() {
    const modal = document.getElementById('coord-modal-notifications');
    if (!modal) return;

    if (modal.style.display === 'flex') {
      modal.style.display = 'none';
    } else {
      modal.style.display = 'flex';
      await this.loadNotificationsList();
    }
  }

  static async loadNotificationsList() {
    const listEl = document.getElementById('coord-notifs-list');
    if (!listEl) return;

    listEl.innerHTML = '<div style="padding: 1.5rem; text-align: center; color: #64748B;">جاري تحميل الإشعارات...</div>';

    try {
      const res = await ChatApi.getCoordinationNotifications();
      if (res && res.success && res.data) {
        const notifs = res.data;
        if (notifs.length === 0) {
          listEl.innerHTML = '<div style="padding: 2rem; text-align: center; color: #64748B;">لا توجد إشعارات جديدة.</div>';
          return;
        }

        listEl.innerHTML = notifs.map(n => `
          <div style="background: ${n.isRead ? '#F8FAFC' : '#E0F2FE'}; border: 1px solid ${n.isRead ? '#E2E8F0' : '#BAE6FD'}; border-radius: 8px; padding: 10px 12px; display: flex; flex-direction: column; gap: 4px; cursor: pointer;" onclick="CoordinationApp.onNotificationClick(${n.taskId || 0}, ${n.id})">
            <div style="display: flex; justify-content: space-between; align-items: center;">
              <span style="font-weight: 800; font-size: 0.88rem; color: #0284C7;">${this.escape(n.title)}</span>
              <span style="font-size: 0.72rem; color: #64748B;">${this.formatDate(n.createdAt)}</span>
            </div>
            <div style="font-size: 0.82rem; color: #1E293B;">${this.escape(n.messagePreview)}</div>
            <div style="font-size: 0.75rem; color: #64748B;">من: ${this.escape(n.senderName || 'موظف')} (${this.escape(n.senderDepartment || 'المنظومة')})</div>
          </div>
        `).join('');
      }
    } catch (e) {
      console.error('loadNotificationsList error:', e);
      listEl.innerHTML = '<div style="padding: 1rem; color: #EF4444; text-align: center;">خطأ في تحميل الإشعارات.</div>';
    }
  }

  static async markAllNotificationsRead() {
    try {
      await ChatApi.markCoordinationNotificationsRead();
      const notifBadge = document.getElementById('coord-notif-badge');
      if (notifBadge) notifBadge.style.display = 'none';
      await this.loadNotificationsList();
    } catch (e) {
      console.warn('markAllNotificationsRead error:', e);
    }
  }

  static async onNotificationClick(taskId, notifId) {
    try {
      await ChatApi.markCoordinationNotificationsRead(notifId);
      const modal = document.getElementById('coord-modal-notifications');
      if (modal) modal.style.display = 'none';
      if (taskId > 0) {
        this.openTaskDetails(taskId);
      }
      this.loadDashboard();
    } catch (e) {
      console.warn('onNotificationClick error:', e);
    }
  }

  /* ------------------------------------------------------------------------
     Real-Time SignalR Event Handlers
     ------------------------------------------------------------------------ */
  static handleNewTaskReceived(task) {
    if (window.ChatApp) {
      ChatApp.showToast(`🚨 مهمة جديدة: ${task.taskNumber} من ${task.employeeName}`, 'info');
    }
    this.loadDashboard();
    this.loadTasks();
  }

  static handleTaskUpdated(task) {
    this.loadDashboard();
    this.loadTasks();
    if (this.activeTaskId === task.id) {
      this.openTaskDetails(task.id);
    }
  }

  static handleNotificationReceived(notif) {
    if (window.ChatApp) {
      ChatApp.showToast(`🔔 ${notif.title}: ${notif.messagePreview}`, 'info');
    }
    this.loadDashboard();
  }

  static appendMessageToActiveTask(msg) {
    const container = document.getElementById('coord-modal-chat-messages');
    if (!container) return;

    const div = document.createElement('div');
    div.innerHTML = this.renderModalChatMessage(msg);
    container.appendChild(div);
    container.scrollTop = container.scrollHeight;
  }

  /* ------------------------------------------------------------------------
     Utilities
     ------------------------------------------------------------------------ */
  static getStatusMeta(status) {
    const s = (status || 'PENDING').toUpperCase();
    if (s === 'PENDING') {
      return {
        label: 'قيد الانتظار',
        icon: '⏳',
        bg: '#FEF3C7',
        color: '#D97706',
        border: '#FDE68A'
      };
    } else if (s === 'IN_PROGRESS') {
      return {
        label: 'جاري العمل',
        icon: '⚙️',
        bg: '#E0F2FE',
        color: '#0284C7',
        border: '#BAE6FD'
      };
    } else if (s === 'COMPLETED') {
      return {
        label: 'تم الانتهاء',
        icon: '✅',
        bg: '#D1FAE5',
        color: '#059669',
        border: '#A7F3D0'
      };
    }
    return {
      label: status,
      icon: '📌',
      bg: '#F1F5F9',
      color: '#475569',
      border: '#E2E8F0'
    };
  }

  static formatDate(dtStr) {
    if (!dtStr) return '—';
    try {
      const d = new Date(dtStr);
      return d.toLocaleDateString('ar-EG', {
        year: 'numeric',
        month: 'short',
        day: 'numeric',
        hour: '2-digit',
        minute: '2-digit'
      });
    } catch {
      return dtStr;
    }
  }

  static formatTimeSnippet(dtStr) {
    if (!dtStr) return '';
    try {
      const d = new Date(dtStr);
      return d.toLocaleTimeString('ar-EG', { hour: '2-digit', minute: '2-digit' });
    } catch {
      return '';
    }
  }

  static escape(str) {
    if (!str) return '';
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#039;');
  }
}

window.CoordinationApp = CoordinationApp;
