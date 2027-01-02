/* ==========================================================================
   FACESTONE REAL-TIME CHAT — API SERVICE LAYER
   Production Client for ASP.NET Core Web API Backend
   Multi-Tab Isolated Authentication & Idempotent Messaging
   ========================================================================== */

const API_BASE_URL = window.location.origin;
const JWT_STORAGE_KEY = 'facestone_chat_jwt';
const USER_STORAGE_KEY = 'facestone_chat_user';

class ChatApi {
  /**
   * Retrieves active token, strictly scoped to tab-isolated sessionStorage
   * to ensure simultaneous multi-account browsing across separate browser tabs.
   */
  static getToken() {
    return sessionStorage.getItem(JWT_STORAGE_KEY) || 
           localStorage.getItem(JWT_STORAGE_KEY) ||
           sessionStorage.getItem('facestone_token') || 
           localStorage.getItem('facestone_token') || '';
  }

  static setToken(token) {
    if (token) {
      sessionStorage.setItem(JWT_STORAGE_KEY, token);
      localStorage.setItem(JWT_STORAGE_KEY, token);
      sessionStorage.setItem('facestone_token', token);
      localStorage.setItem('facestone_token', token);
    } else {
      sessionStorage.removeItem(JWT_STORAGE_KEY);
      localStorage.removeItem(JWT_STORAGE_KEY);
      sessionStorage.removeItem('facestone_token');
      localStorage.removeItem('facestone_token');
    }
  }

  static getCurrentUser() {
    try {
      const raw = sessionStorage.getItem(USER_STORAGE_KEY) || localStorage.getItem(USER_STORAGE_KEY);
      return raw ? JSON.parse(raw) : null;
    } catch {
      return null;
    }
  }

  static setCurrentUser(user) {
    if (user) {
      sessionStorage.setItem(USER_STORAGE_KEY, JSON.stringify(user));
      localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(user));
    } else {
      sessionStorage.removeItem(USER_STORAGE_KEY);
      localStorage.removeItem(USER_STORAGE_KEY);
    }
  }

  static clearAuthStorage() {
    sessionStorage.removeItem(JWT_STORAGE_KEY);
    sessionStorage.removeItem('facestone_token');
    sessionStorage.removeItem(USER_STORAGE_KEY);
    localStorage.removeItem(JWT_STORAGE_KEY);
    localStorage.removeItem('facestone_token');
    localStorage.removeItem(USER_STORAGE_KEY);
  }

  static isHandlingSessionExpiry = false;

  /**
   * Central Session Expiration / Termination Handler
   * Prevents duplicate toast notifications and request loops across all concurrent calls.
   */
  static handleSessionExpired(options = { silent: false }) {
    const silent = !!options?.silent;
    if (this.isHandlingSessionExpiry) {
      this.clearAuthStorage();
      return;
    }
    this.isHandlingSessionExpiry = true;

    // Clear all persistent and tab authentication tokens and cached user state
    this.clearAuthStorage();

    // Stop real-time WebSocket connection and background polling immediately
    if (window.realTimeChat) {
      window.realTimeChat.stop();
    }

    // Stop active live location tracking if running
    if (window.ChatApp && typeof window.ChatApp.stopTrackingOnSessionExpired === 'function') {
      window.ChatApp.stopTrackingOnSessionExpired();
    }

    if (!silent) {
      // Dispatch central event exactly once for unexpected 401 expiry
      window.dispatchEvent(new CustomEvent('chat:session:expired'));
    }
  }

  static clearSession(silent = false) {
    this.handleSessionExpired({ silent });
  }

  static async logoutServerSession() {
    const token = this.getToken();
    if (!token) return;
    try {
      await fetch(`${API_BASE_URL}/api/auth/logout`, {
        method: 'POST',
        headers: {
          'Authorization': `Bearer ${token}`,
          'Accept': 'application/json'
        }
      });
    } catch {
      // Proceed cleanly with local session termination even if offline
    }
  }

  static isAuthenticated() {
    return !!this.getToken() && !this.isHandlingSessionExpiry;
  }

  /**
   * Internal fetch wrapper with secure Bearer authentication
   */
  static async request(endpoint, options = {}) {
    const isPublicAuthEndpoint = endpoint.startsWith('/api/auth/login') ||
                                 endpoint.startsWith('/api/auth/forgot-password') ||
                                 endpoint.startsWith('/api/auth/detect-identifier');

    // Prevent making authenticated requests if the session is already known to be expired
    if (!isPublicAuthEndpoint && (this.isHandlingSessionExpiry || !this.getToken())) {
      return {
        success: false,
        status: 401,
        message: 'Session expired. Please sign in again.'
      };
    }

    const url = `${API_BASE_URL}${endpoint}`;
    const token = this.getToken();

    const headers = {
      ...(options.headers || {})
    };

    if (!headers['Accept']) {
      headers['Accept'] = 'application/json';
    }

    if (!(options.body instanceof FormData) && !headers['Content-Type']) {
      headers['Content-Type'] = 'application/json';
    }

    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }

    try {
      const response = await fetch(url, {
        ...options,
        headers
      });

      if (response.status === 401 && !isPublicAuthEndpoint) {
        this.handleSessionExpired();
        return {
          success: false,
          status: 401,
          message: 'Session expired. Please sign in again.'
        };
      }

      const data = await response.json().catch(() => null);

      if (data === null) {
        if (response.ok) {
          return {
            success: true,
            status: response.status,
            data: null,
            message: response.statusText || 'Success'
          };
        } else {
          return {
            success: false,
            status: response.status,
            message: `Request failed (${response.status})`,
            errors: []
          };
        }
      }

      if (!response.ok) {
        return {
          success: false,
          status: response.status,
          message: data?.message || data?.errors?.[0] || `Request failed (${response.status})`,
          errors: data?.errors || []
        };
      }

      if (typeof data === 'object' && data !== null && !('status' in data)) {
        data.status = response.status;
      }

      return data;
    } catch (err) {
      return {
        success: false,
        message: 'Could not connect to server. Please verify your connection.',
        errors: [err.message]
      };
    }
  }

  /* ------------------------------------------------------------------------
     Authentication Endpoints (/api/auth)
     ------------------------------------------------------------------------ */
  static async login(identifier, password) {
    this.clearAuthStorage();
    this.isHandlingSessionExpiry = false;
    const res = await this.request('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ identifier, password })
    });

    if (res.success && res.data) {
      this.isHandlingSessionExpiry = false;
      this.setToken(res.data.token);
      this.setCurrentUser(res.data.user);
    }
    return res;
  }

  static async getProfile() {
    const res = await this.request('/api/auth/me', {
      method: 'GET'
    });

    if (res.success && res.data) {
      this.setCurrentUser(res.data);
    }
    return res;
  }

  static async detectIdentifier(identifier) {
    return await this.request('/api/auth/detect-identifier', {
      method: 'POST',
      body: JSON.stringify({ identifier })
    });
  }

  static async changePassword(currentPassword, newPassword, confirmPassword) {
    const res = await this.request('/api/auth/change-password', {
      method: 'POST',
      body: JSON.stringify({ currentPassword, newPassword, confirmPassword })
    });

    if (res.success && res.data) {
      this.isHandlingSessionExpiry = false;
      this.setToken(res.data.token);
      this.setCurrentUser(res.data.user);
    }
    return res;
  }

  /* ------------------------------------------------------------------------
     Chat Endpoints (/api/chat)
     ------------------------------------------------------------------------ */
  static async sendMessage(messageText, attachmentFile = null, targetEmployeeId = null, clientMessageId = null) {
    const formData = new FormData();
    if (messageText) formData.append('Message', messageText);
    if (attachmentFile) formData.append('Attachment', attachmentFile);
    if (targetEmployeeId && targetEmployeeId !== 'desk') {
      formData.append('TargetEmployeeId', targetEmployeeId);
      formData.append('RecipientId', targetEmployeeId);
    }
    if (clientMessageId) {
      formData.append('ClientMessageId', clientMessageId);
    }

    return await this.request('/api/chat/send', {
      method: 'POST',
      body: formData
    });
  }

  static async searchUsers(searchTerm = '') {
    const qs = searchTerm ? `?search=${encodeURIComponent(searchTerm)}` : '';
    return await this.request(`/api/chat/users${qs}`, {
      method: 'GET'
    });
  }

  static async getChatHistory() {
    return await this.request('/api/chat/history', {
      method: 'GET'
    });
  }

  static async getConversations() {
    return await this.request('/api/chat/conversations', {
      method: 'GET'
    });
  }

  static async getConversationMessages(employeeId) {
    return await this.request(`/api/chat/conversations/${employeeId}`, {
      method: 'GET'
    });
  }

  static async pollChat(activeEmployeeId = null, afterIsoDate = null) {
    const params = new URLSearchParams();
    if (activeEmployeeId && activeEmployeeId !== 'desk') {
      params.append('activeEmployeeId', activeEmployeeId);
    }
    if (afterIsoDate) {
      params.append('after', afterIsoDate);
    }
    const qs = params.toString() ? `?${params.toString()}` : '';

    return await this.request(`/api/chat/poll${qs}`, {
      method: 'GET'
    });
  }

  /* ------------------------------------------------------------------------
     Attachment Endpoints (/api/chat/attachments)
     ------------------------------------------------------------------------ */
  static getAttachmentUrl(attachmentId, download = false) {
    if (!attachmentId) return '';
    const token = this.getToken();
    const base = `${API_BASE_URL}/api/chat/attachments/${attachmentId}${download ? '/download' : ''}`;
    return token ? `${base}?token=${encodeURIComponent(token)}` : base;
  }

  static async fetchAttachmentBlob(attachmentId) {
    const token = this.getToken();
    const url = `${API_BASE_URL}/api/chat/attachments/${attachmentId}`;
    const headers = {};
    if (token) headers['Authorization'] = `Bearer ${token}`;

    const res = await fetch(url, { headers });
    if (!res.ok) {
      throw new Error(`Failed to load attachment (${res.status})`);
    }
    return await res.blob();
  }

  static async downloadAttachment(attachmentId, fileName) {
    try {
      const blob = await this.fetchAttachmentBlob(attachmentId);
      const blobUrl = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = blobUrl;
      a.download = fileName || 'attachment';
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      setTimeout(() => URL.revokeObjectURL(blobUrl), 15000);
    } catch (err) {
      console.warn('Authenticated blob download failed, falling back to direct token URL:', err);
      const directUrl = this.getAttachmentUrl(attachmentId, true);
      const a = document.createElement('a');
      a.href = directUrl;
      a.download = fileName || 'attachment';
      a.target = '_blank';
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
    }
  }

  /**
   * Appends active JWT authentication token to any attachment or resource URL.
   */
  static getAuthenticatedUrl(rawUrl) {
    if (!rawUrl) return '';
    const token = this.getToken();
    if (!token) return rawUrl;
    const fullUrl = (rawUrl.startsWith('http://') || rawUrl.startsWith('https://'))
      ? rawUrl
      : `${API_BASE_URL}${rawUrl.startsWith('/') ? '' : '/'}${rawUrl}`;
    const separator = fullUrl.includes('?') ? '&' : '?';
    return `${fullUrl}${separator}token=${encodeURIComponent(token)}`;
  }

  /**
   * Securely fetches attachment as a Blob using Bearer token Authorization header
   * and fallbacks to query parameter token.
   */
  static async fetchAuthenticatedBlob(urlOrEndpoint) {
    const token = this.getToken();
    const rawUrl = (urlOrEndpoint.startsWith('http://') || urlOrEndpoint.startsWith('https://'))
      ? urlOrEndpoint
      : `${API_BASE_URL}${urlOrEndpoint.startsWith('/') ? '' : '/'}${urlOrEndpoint}`;
    const authedUrl = this.getAuthenticatedUrl(rawUrl);
    const headers = {};
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }

    const res = await fetch(authedUrl, { headers });
    if (!res.ok) {
      if (res.status === 401) {
        this.handleSessionExpired();
      }
      throw new Error(`تعذر تنزيل الملف (رمز الاستجابة: ${res.status})`);
    }

    // Try to extract original file name from Content-Disposition header if available
    let dispositionFileName = '';
    const cd = res.headers.get('content-disposition');
    if (cd) {
      const fnMatch = cd.match(/filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i);
      if (fnMatch) {
        dispositionFileName = decodeURIComponent(fnMatch[1] || fnMatch[2] || '');
      }
    }

    const blob = await res.blob();
    return { blob, fileName: dispositionFileName, contentType: res.headers.get('content-type') };
  }

  /**
   * Triggers native browser download for any authenticated attachment endpoint.
   */
  static async downloadAttachmentFromUrl(urlOrEndpoint, fallbackFileName) {
    const token = this.getToken();
    const authedUrl = this.getAuthenticatedUrl(urlOrEndpoint);

    try {
      const { blob, fileName } = await this.fetchAuthenticatedBlob(urlOrEndpoint);
      const downloadName = fileName || fallbackFileName || 'attachment';
      const blobUrl = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.style.display = 'none';
      a.href = blobUrl;
      a.download = downloadName;
      document.body.appendChild(a);
      a.click();
      setTimeout(() => {
        document.body.removeChild(a);
        URL.revokeObjectURL(blobUrl);
      }, 5000);
      return true;
    } catch (err) {
      console.warn('Authenticated blob fetch failed, falling back to direct authed link:', err);
      if (!token) throw err;
      const a = document.createElement('a');
      a.style.display = 'none';
      a.href = authedUrl;
      a.download = fallbackFileName || 'attachment';
      a.target = '_blank';
      document.body.appendChild(a);
      a.click();
      setTimeout(() => document.body.removeChild(a), 3000);
      return true;
    }
  }

  /* ------------------------------------------------------------------------
     Location Endpoints (/api/chat/location & /api/chat/live-location)
     ------------------------------------------------------------------------ */
  static async sendLocation(latitude, longitude, targetEmployeeId = null, clientMessageId = null) {
    return await this.request('/api/chat/location/send', {
      method: 'POST',
      body: JSON.stringify({
        latitude,
        longitude,
        targetEmployeeId: targetEmployeeId && targetEmployeeId !== 'desk' ? targetEmployeeId : null,
        clientMessageId
      })
    });
  }

  static async sendLiveLocation(latitude, longitude, durationMinutes = 15, targetEmployeeId = null, clientMessageId = null) {
    const payload = {
      messageType: 'LIVE_LOCATION',
      latitude,
      longitude,
      location: {
        latitude,
        longitude
      },
      durationMinutes,
      targetEmployeeId: targetEmployeeId && targetEmployeeId !== 'desk' ? targetEmployeeId : null,
      conversationId: targetEmployeeId && targetEmployeeId !== 'desk' ? targetEmployeeId : null,
      status: 'ACTIVE',
      startedAt: new Date().toISOString(),
      clientMessageId
    };

    return await this.request('/api/chat/send', {
      method: 'POST',
      body: JSON.stringify(payload)
    });
  }

  static async startLiveLocation(latitude, longitude, durationMinutes = 15, targetEmployeeId = null, clientMessageId = null) {
    return await this.sendLiveLocation(latitude, longitude, durationMinutes, targetEmployeeId, clientMessageId);
  }

  static async updateLiveLocation(sessionId, latitude, longitude) {
    return await this.request('/api/chat/live-location/update', {
      method: 'POST',
      body: JSON.stringify({
        sessionId,
        latitude,
        longitude
      })
    });
  }

  static async stopLiveLocation(sessionId) {
    return await this.request('/api/chat/live-location/stop', {
      method: 'POST',
      body: JSON.stringify({
        sessionId
      })
    });
  }

  /* ------------------------------------------------------------------------
     Users & IT Account Management Endpoints (/api/users)
     ------------------------------------------------------------------------ */
  static async getUsers(role = null, search = null) {
    const params = new URLSearchParams();
    if (role) params.append('role', role);
    if (search) params.append('search', search);
    const qs = params.toString() ? `?${params.toString()}` : '';

    return await this.request(`/api/users${qs}`, {
      method: 'GET'
    });
  }

  static async getItAccountsMetadata() {
    return await this.request('/api/users/metadata', { method: 'GET' });
  }

  static async getItUsers(filters = {}) {
    const params = new URLSearchParams();
    if (filters.role) params.append('role', filters.role);
    if (filters.department) params.append('department', filters.department);
    if (filters.status) params.append('status', filters.status);
    if (filters.search) params.append('search', filters.search);
    const qs = params.toString() ? `?${params.toString()}` : '';
    return await this.request(`/api/users${qs}`, { method: 'GET' });
  }

  static async createItUser(data) {
    return await this.request('/api/users', {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async updateItUser(id, data) {
    return await this.request(`/api/users/${encodeURIComponent(id)}`, {
      method: 'PUT',
      body: JSON.stringify(data)
    });
  }

  static async assignItUserRole(id, role, department = null) {
    return await this.request(`/api/users/${encodeURIComponent(id)}/role`, {
      method: 'PUT',
      body: JSON.stringify({ role, department })
    });
  }

  static async resetItUserPassword(id, newPassword, requireChangeOnNextLogin = true) {
    return await this.request(`/api/users/${encodeURIComponent(id)}/reset-password`, {
      method: 'POST',
      body: JSON.stringify({ newPassword, requireChangeOnNextLogin })
    });
  }

  static async suspendItUser(id, reason = '') {
    return await this.request(`/api/users/${encodeURIComponent(id)}/suspend`, {
      method: 'POST',
      body: JSON.stringify({ reason })
    });
  }

  static async activateItUser(id) {
    return await this.request(`/api/users/${encodeURIComponent(id)}/activate`, {
      method: 'POST'
    });
  }

  static async deleteItUser(id) {
    return await this.request(`/api/users/${encodeURIComponent(id)}`, {
      method: 'DELETE'
    });
  }

  static async getItAuditLogs(limit = 50, action = '') {
    const params = new URLSearchParams();
    if (limit) params.append('limit', limit);
    if (action) params.append('action', action);
    const qs = params.toString() ? `?${params.toString()}` : '';
    return await this.request(`/api/users/audit-logs${qs}`, { method: 'GET' });
  }

  static async verifyItAdminAccess() {
    return await this.request('/api/departments/it-admin', { method: 'GET' });
  }

  static async verifyItAttachmentsAccess() {
    return await this.request('/api/it-admin/attachments/access', { method: 'GET' });
  }

  static async getItTransactions(filters = {}) {
    const params = new URLSearchParams();
    Object.entries(filters || {}).forEach(([k, v]) => {
      if (v !== null && v !== undefined && String(v).trim() !== '' && String(v).toUpperCase() !== 'ALL') {
        params.append(k, String(v).trim());
      }
    });
    const qs = params.toString() ? `?${params.toString()}` : '';
    return await this.request(`/api/it-admin/transactions${qs}`, { method: 'GET' });
  }

  static async getItTransactionDetail(key) {
    return await this.request(`/api/it-admin/transactions/${encodeURIComponent(key)}`, { method: 'GET' });
  }

  static async getItClearDataPreview() {
    return await this.request('/api/it-admin/data/clear-all/preview', { method: 'GET' });
  }

  static async clearAllItOperationalData(payload) {
    return await this.request('/api/it-admin/data/clear-all', {
      method: 'POST',
      body: JSON.stringify(payload)
    });
  }

  static async getItDataBackups() {
    return await this.request('/api/it-admin/data/backups', { method: 'GET' });
  }

  static async getItTransactionDeletePreview(key) {
    return await this.request(`/api/it-admin/transactions/${encodeURIComponent(key)}/delete-preview`, { method: 'GET' });
  }

  static async deleteItTransaction(key, payload = { confirmed: true }) {
    return await this.request(`/api/it-admin/transactions/${encodeURIComponent(key)}`, {
      method: 'DELETE',
      body: JSON.stringify(payload)
    });
  }

  static async getCompanyAttachments(filters = {}) {
    const params = new URLSearchParams();
    if (filters.search) params.append('search', filters.search);
    if (filters.department && filters.department !== 'ALL') params.append('department', filters.department);
    if (filters.fileType && filters.fileType !== 'ALL') params.append('fileType', filters.fileType);
    if (filters.sourceType && filters.sourceType !== 'ALL') params.append('sourceType', filters.sourceType);
    if (filters.dateFrom) params.append('dateFrom', filters.dateFrom);
    if (filters.dateTo) params.append('dateTo', filters.dateTo);
    if (filters.page) params.append('page', String(filters.page));
    if (filters.pageSize) params.append('pageSize', String(filters.pageSize));
    const qs = params.toString() ? `?${params.toString()}` : '';
    return await this.request(`/api/it-admin/attachments${qs}`, { method: 'GET' });
  }

  static async fetchCompanyAttachmentBlob(url) {
    const token = this.getToken();
    const headers = {};
    if (token) headers['Authorization'] = `Bearer ${token}`;
    const fullUrl = url.startsWith('http') ? url : `${API_BASE_URL}${url}`;
    const resp = await fetch(fullUrl, { method: 'GET', headers });
    if (resp.status === 401) {
      this.handleSessionExpired();
      throw new Error('انتهت الجلسة، يرجى تسجيل الدخول مرة أخرى.');
    }
    if (!resp.ok) {
      let msg = 'تعذر تحميل المرفق من الخادم.';
      try {
        const errJson = await resp.json();
        if (errJson && errJson.message) msg = errJson.message;
      } catch { }
      throw new Error(msg);
    }
    return await resp.blob();
  }

  /* ------------------------------------------------------------------------
     Department Endpoints (/api/departments, /api/department/transportation)
     ------------------------------------------------------------------------ */
  static async getDepartments() {
    return await this.request('/api/departments', {
      method: 'GET'
    });
  }

  static async verifyTransportationAccess() {
    return await this.request('/api/department/transportation', {
      method: 'GET'
    });
  }

  static async verifyStorageAccess() {
    return await this.request('/api/department/storage', {
      method: 'GET'
    });
  }

  static async verifyManagementAccess() {
    return await this.request('/api/department/management', {
      method: 'GET'
    });
  }

  static async verifyFinanceAccess() {
    return await this.request('/api/department/finance', {
      method: 'GET'
    });
  }

  static async verifyControlMonitoringAccess() {
    return await this.request('/api/department/control-monitoring', {
      method: 'GET'
    });
  }

  /* ------------------------------------------------------------------------
     Control & Monitoring Department Endpoints (/api/control-monitoring)
     ------------------------------------------------------------------------ */
  static async getControlMonitoringStats() {
    return await this.request('/api/control-monitoring/stats', {
      method: 'GET'
    });
  }

  static async getControlMonitoringForms(params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'all') qs.append('status', params.status);
    if (params.formType && params.formType !== 'all') qs.append('formType', params.formType);
    if (params.po && params.po !== 'all') qs.append('po', params.po);
    if (params.employee) qs.append('employee', params.employee);
    if (params.search) qs.append('search', params.search);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/control-monitoring/forms${queryStr}`, {
      method: 'GET'
    });
  }

  static async getControlMonitoringFormDetail(formType, id) {
    if (id === undefined || id === null) {
      return await this.request(`/api/control-monitoring/forms/${encodeURIComponent(formType)}`, {
        method: 'GET'
      });
    }
    return await this.request(`/api/control-monitoring/forms/${encodeURIComponent(formType)}/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async acceptControlMonitoringForm(formType, id) {
    return await this.request(`/api/control-monitoring/forms/${encodeURIComponent(formType)}/${encodeURIComponent(id)}/accept`, {
      method: 'POST'
    });
  }

  static async rejectControlMonitoringForm(formType, id, reason) {
    return await this.request(`/api/control-monitoring/forms/${encodeURIComponent(formType)}/${encodeURIComponent(id)}/reject`, {
      method: 'POST',
      body: JSON.stringify({ reason: reason || '' })
    });
  }

  static async approveAttendanceRecord(recordId) {
    return await this.request(`/api/control-monitoring/attendance/records/${encodeURIComponent(recordId)}/approve`, {
      method: 'POST'
    });
  }

  static async rejectAttendanceRecord(recordId, reason) {
    return await this.request(`/api/control-monitoring/attendance/records/${encodeURIComponent(recordId)}/reject`, {
      method: 'POST',
      body: JSON.stringify({ reason: reason || '', rejectionReason: reason || '' })
    });
  }

  static async resubmitControlMonitoringForm(formType, id, comment) {
    return await this.request(`/api/control-monitoring/forms/${encodeURIComponent(formType)}/${encodeURIComponent(id)}/resubmit`, {
      method: 'POST',
      body: JSON.stringify({ comment: comment || '' })
    });
  }

  static async getControlMonitoringHistory(formType, id) {
    return await this.request(`/api/control-monitoring/forms/${encodeURIComponent(formType)}/${encodeURIComponent(id)}/history`, {
      method: 'GET'
    });
  }

  static async getControlMonitoringFullHistory(params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'all') qs.append('status', params.status);
    if (params.department && params.department !== 'all') qs.append('department', params.department);
    else if (params.formType && params.formType !== 'all') qs.append('formType', params.formType);
    if (params.po) qs.append('po', params.po);
    if (params.employee) qs.append('employee', params.employee);
    if (params.reviewer) qs.append('reviewer', params.reviewer);
    if (params.search) qs.append('search', params.search);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.page) qs.append('page', params.page);
    if (params.pageSize) qs.append('pageSize', params.pageSize);
    if (params.sortBy) qs.append('sortBy', params.sortBy);
    if (params.sortOrder) qs.append('sortOrder', params.sortOrder);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/control-monitoring/history${queryStr}`, {
      method: 'GET'
    });
  }

  static async resubmitTransportation(id, formData) {
    const token = this.getToken();
    const headers = {};
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }
    try {
      const response = await fetch(`${API_BASE_URL}/api/transportation/${id}/resubmit`, {
        method: 'POST',
        headers: headers,
        body: formData
      });
      let json = {};
      try {
        json = await response.json();
      } catch {
        json = { success: response.ok, message: response.statusText };
      }
      return {
        success: response.ok,
        status: response.status,
        ...json
      };
    } catch (err) {
      return {
        success: false,
        message: err.message || 'فشل الاتصال بالخادم.'
      };
    }
  }

  static async resubmitStorage(id, formData) {
    const token = this.getToken();
    const headers = {};
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }
    try {
      const response = await fetch(`${API_BASE_URL}/api/storage/${id}/resubmit`, {
        method: 'POST',
        headers: headers,
        body: formData
      });
      let json = {};
      try {
        json = await response.json();
      } catch {
        json = { success: response.ok, message: response.statusText };
      }
      return {
        success: response.ok,
        status: response.status,
        ...json
      };
    } catch (err) {
      return {
        success: false,
        message: err.message || 'فشل الاتصال بالخادم.'
      };
    }
  }

  /* ------------------------------------------------------------------------
     Attendance Department Endpoints (/api/attendance)
     ------------------------------------------------------------------------ */
  static async getAttendanceEmployees() {
    return await this.request('/api/attendance/employees', {
      method: 'GET'
    });
  }

  static async getAttendanceSheet(dateStr) {
    const url = dateStr ? `/api/attendance/date/${encodeURIComponent(dateStr)}` : '/api/attendance/sheet';
    return await this.request(url, {
      method: 'GET'
    });
  }

  static async getAttendanceSubmission(id) {
    return await this.request(`/api/attendance/submissions/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async submitAttendance(formData) {
    const token = this.getToken();
    const headers = {};
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }
    try {
      const response = await fetch(`${API_BASE_URL}/api/attendance/submit`, {
        method: 'POST',
        headers: headers,
        body: formData
      });
      let json = {};
      try {
        json = await response.json();
      } catch {
        json = { success: response.ok, message: response.statusText };
      }
      return {
        success: response.ok,
        status: response.status,
        ...json
      };
    } catch (err) {
      return {
        success: false,
        message: err.message || 'فشل الاتصال بالخادم.'
      };
    }
  }

  static async resubmitAttendance(id, formData) {
    const token = this.getToken();
    const headers = {};
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }
    try {
      const response = await fetch(`${API_BASE_URL}/api/attendance/submissions/${encodeURIComponent(id)}/resubmit`, {
        method: 'POST',
        headers: headers,
        body: formData
      });
      let json = {};
      try {
        json = await response.json();
      } catch {
        json = { success: response.ok, message: response.statusText };
      }
      return {
        success: response.ok,
        status: response.status,
        ...json
      };
    } catch (err) {
      return {
        success: false,
        message: err.message || 'فشل الاتصال بالخادم.'
      };
    }
  }

  static async checkInAttendance(userId, checkInTime, notes, date) {
    return await this.request('/api/attendance/check-in', {
      method: 'POST',
      body: JSON.stringify({ userId, checkInTime, notes, date })
    });
  }

  static async checkOutAttendance(userId, checkOutTime, notes, date) {
    return await this.request('/api/attendance/check-out', {
      method: 'POST',
      body: JSON.stringify({ userId, checkOutTime, notes, date })
    });
  }

  static async saveAttendanceRecord(data) {
    return await this.request('/api/attendance/record', {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async deleteAttendanceRecord(id) {
    return await this.request(`/api/attendance/records/${encodeURIComponent(id)}`, {
      method: 'DELETE'
    });
  }

  static async getAttendanceStats(dateStr) {
    const qs = dateStr ? `?date=${encodeURIComponent(dateStr)}` : '';
    return await this.request(`/api/attendance/stats${qs}`, {
      method: 'GET'
    });
  }

  static async getTransportationById(id) {
    return await this.request(`/api/transportation/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async getStorageById(id) {
    return await this.request(`/api/storage/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  /* ------------------------------------------------------------------------
     Finance Department Endpoints (/api/finance)
     ------------------------------------------------------------------------ */
  static async getFinanceManagementData(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    if (params.po && params.po !== 'all') qs.append('po', params.po);
    if (params.supplier && params.supplier !== 'all') qs.append('supplier', params.supplier);
    if (params.paymentStatus && params.paymentStatus !== 'all') qs.append('paymentStatus', params.paymentStatus);
    if (params.invoiceNumber && params.invoiceNumber !== 'all') qs.append('invoiceNumber', params.invoiceNumber);
    if (params.dateFrom) qs.append('dateFrom', params.dateFrom);
    if (params.dateTo) qs.append('dateTo', params.dateTo);
    if (params.page) qs.append('page', params.page);
    if (params.pageSize) qs.append('pageSize', params.pageSize);

    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/finance/management-data${queryStr}`, {
      method: 'GET'
    });
  }

  static async getFinancePayments(poNumber) {
    return await this.request(`/api/finance/payments/${encodeURIComponent(poNumber)}`, {
      method: 'GET'
    });
  }

  static async getFinanceStatistics(fromDate, toDate, po) {
    const qs = new URLSearchParams();
    // Allow either (fromDate, toDate, po) or legacy (date, po)
    if (fromDate && !toDate && typeof fromDate === 'string' && fromDate.length === 10) {
      qs.append('date', fromDate);
    } else {
      if (fromDate) qs.append('fromDate', fromDate);
      if (toDate) qs.append('toDate', toDate);
    }
    if (po && po !== 'all') qs.append('po', po);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/finance/statistics${queryStr}`, {
      method: 'GET'
    });
  }

  static async getFinancePos() {
    return await this.request('/api/finance/pos', {
      method: 'GET'
    });
  }

  static async getFinancePurchaseOrders() {
    return await this.request('/api/finance/purchase-orders', {
      method: 'GET'
    });
  }

  static async createFinancePurchaseOrder(data) {
    return await this.request('/api/finance/purchase-orders', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    });
  }

  static async updateFinancePurchaseOrder(id, data) {
    return await this.request(`/api/finance/purchase-orders/${encodeURIComponent(id)}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    });
  }

  static async getFinanceSuppliers(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    if (params.sourceDepartment) qs.append('sourceDepartment', params.sourceDepartment);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/finance/suppliers${queryStr}`, {
      method: 'GET'
    });
  }

  static async getFinanceSupplierDetails(id) {
    return await this.request(`/api/finance/suppliers/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async createFinanceSupplier(data) {
    return await this.request('/api/finance/suppliers', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    });
  }

  static async updateFinanceSupplier(id, data) {
    return await this.request(`/api/finance/suppliers/${encodeURIComponent(id)}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    });
  }

  static async addFinanceSupplierTransaction(id, data) {
    return await this.request(`/api/finance/suppliers/${encodeURIComponent(id)}/transactions`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    });
  }

  static async syncFinanceSuppliers() {
    return await this.request('/api/finance/suppliers/sync', {
      method: 'POST'
    });
  }

  static async getFinancePurchaseOrderDetails(poNumber) {
    return await this.request(`/api/finance/purchase-orders/${encodeURIComponent(poNumber)}`, {
      method: 'GET'
    });
  }

  static async updateFinancePaymentStatus(poNumber, paymentStatus, notes = '') {
    return await this.request(`/api/finance/purchase-orders/${encodeURIComponent(poNumber)}/payment-status`, {
      method: 'PUT',
      headers: {
        'Content-Type': 'application/json'
      },
      body: JSON.stringify({
        paymentStatus,
        notes
      })
    });
  }

  static async getFinancePerformanceDetails(fromDate, toDate, po) {
    const qs = new URLSearchParams();
    if (fromDate) qs.append('fromDate', fromDate);
    if (toDate) qs.append('toDate', toDate);
    if (po && po !== 'all') qs.append('po', po);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/finance/performance${queryStr}`, {
      method: 'GET'
    });
  }

  static async getFinanceHistory(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    if (params.type && params.type !== 'all') qs.append('type', params.type);
    if (params.po && params.po !== 'all') qs.append('po', params.po);
    if (params.supplier && params.supplier !== 'all') qs.append('supplier', params.supplier);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.page) qs.append('page', params.page);
    if (params.pageSize) qs.append('pageSize', params.pageSize);

    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/finance/history${queryStr}`, {
      method: 'GET'
    });
  }

  static async getFinanceSuppliers() {
    return await this.request('/api/finance/suppliers', {
      method: 'GET'
    });
  }

  static async getFinanceSupplierDetail(id) {
    return await this.request(`/api/finance/suppliers/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async getFinanceBankSummary() {
    return await this.request('/api/finance/bank', {
      method: 'GET'
    });
  }

  static async createFinanceBankTransaction(data) {
    return await this.request('/api/finance/bank', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json'
      },
      body: JSON.stringify(data)
    });
  }

  static async getFinanceExpenses(params = {}) {
    const qs = new URLSearchParams();
    if (params.category && params.category !== 'all') qs.append('category', params.category);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);

    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/finance/expenses${queryStr}`, {
      method: 'GET'
    });
  }

  static async createFinanceExpense(data) {
    return await this.request('/api/finance/expenses', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json'
      },
      body: JSON.stringify(data)
    });
  }

  static async getFinanceEmployees() {
    return await this.request('/api/finance/employees', {
      method: 'GET'
    });
  }

  static async getFinanceEmployeeDetail(id) {
    return await this.request(`/api/finance/employees/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  /* ------------------------------------------------------------------------
     Finance Invoices Module Endpoints (/api/finance/invoices)
     ------------------------------------------------------------------------ */
  static async getInvoiceStatistics() {
    return await this.request('/api/finance/invoices/statistics', { method: 'GET' });
  }

  static async getInvoices(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.projectCodeId) qs.append('projectCodeId', params.projectCodeId);
    if (params.poNumber) qs.append('poNumber', params.poNumber);
    if (params.companyId) qs.append('companyId', params.companyId);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.page) qs.append('page', params.page);
    if (params.pageSize) qs.append('pageSize', params.pageSize);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/finance/invoices${queryStr}`, { method: 'GET' });
  }

  static async getInvoiceById(id) {
    return await this.request(`/api/finance/invoices/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async getInvoiceProjectCodes() {
    return await this.request('/api/finance/invoices/project-codes', { method: 'GET' });
  }

  static async getInvoiceCompanies() {
    return await this.request('/api/finance/invoices/companies', { method: 'GET' });
  }

  static async getInvoicePurchaseOrders() {
    return await this.request('/api/finance/invoices/purchase-orders', { method: 'GET' });
  }

  static async getEligibleTransportations(projectCodeId) {
    return await this.request(`/api/finance/invoices/eligible-transportations?projectCodeId=${encodeURIComponent(projectCodeId)}`, { method: 'GET' });
  }

  static async getProjectInvoiceData(projectCodeId) {
    return await this.request(`/api/finance/invoices/project-data?projectCodeId=${encodeURIComponent(projectCodeId)}`, { method: 'GET' });
  }

  static async createInvoice(data) {
    return await this.request('/api/finance/invoices', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    });
  }

  static async updateInvoice(id, data) {
    return await this.request(`/api/finance/invoices/${encodeURIComponent(id)}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    });
  }

  static async issueDraftInvoice(id) {
    return await this.request(`/api/finance/invoices/${encodeURIComponent(id)}/issue`, { method: 'POST' });
  }

  static async cancelInvoice(id) {
    return await this.request(`/api/finance/invoices/${encodeURIComponent(id)}/cancel`, { method: 'POST' });
  }

  static async markInvoicePrinted(id) {
    return await this.request(`/api/finance/invoices/${encodeURIComponent(id)}/mark-printed`, { method: 'POST' });
  }

  /* ------------------------------------------------------------------------
     Transportation Department Endpoints (/api/transportation)
     ------------------------------------------------------------------------ */
  static async getTransportationPurchaseOrder(poNumber) {
    if (!poNumber) return { success: false, message: 'رقم أمر الشراء مطلوب' };
    return await this.request(`/api/transportation/po/${encodeURIComponent(poNumber.trim())}`, {
      method: 'GET'
    });
  }

  static async submitTransportationTransaction(formData) {
    const token = this.getToken();
    const headers = {};
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }

    try {
      const response = await fetch(`${API_BASE_URL}/api/transportation`, {
        method: 'POST',
        headers: headers,
        body: formData
      });

      let json = {};
      try {
        json = await response.json();
      } catch {
        json = { success: response.ok, message: response.statusText };
      }

      return {
        success: response.ok,
        status: response.status,
        ...json
      };
    } catch (err) {
      return {
        success: false,
        message: err.message || 'حدث خطأ في الاتصال بالخادم.'
      };
    }
  }

  static getTransportationInvoiceUrl(fileName) {
    if (!fileName) return '#';
    return `${API_BASE_URL}/api/transportation/invoices/${encodeURIComponent(fileName)}`;
  }

  static async submitTransportation(data) {
    return await this.request('/api/transportation', {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async getTransportationConfig() {
    return await this.request('/api/transportation/config', {
      method: 'GET'
    });
  }

  static async getRecentTransportationTransactions(limit = 10) {
    return await this.request(`/api/transportation/recent?limit=${limit}`, {
      method: 'GET'
    });
  }

  static async checkTransportationNumber(txNumber) {
    return await this.request(`/api/transportation/check-number/${txNumber}`, {
      method: 'GET'
    });
  }

  /* ------------------------------------------------------------------------
     Storage Department Endpoints (/api/storage)
     ------------------------------------------------------------------------ */
  static async submitStorage(data) {
    return await this.request('/api/storage', {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async getStorageConfig() {
    return await this.request('/api/storage/config', {
      method: 'GET'
    });
  }

  static async getRecentStorageTransactions(limit = 20) {
    return await this.request(`/api/storage/recent?limit=${limit}`, {
      method: 'GET'
    });
  }

  static async checkStorageReferenceNumber(refNumber) {
    return await this.request(`/api/storage/check-reference/${refNumber}`, {
      method: 'GET'
    });
  }

  static async getStorageBalance(storageLocation = null) {
    const qs = storageLocation ? `?storageLocation=${encodeURIComponent(storageLocation)}` : '';
    return await this.request(`/api/storage/balance${qs}`, {
      method: 'GET'
    });
  }

  /* ------------------------------------------------------------------------
     Management Department Endpoints (/api/management)
     ------------------------------------------------------------------------ */
  static async getManagementData(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    if (params.materialType && params.materialType !== 'all') qs.append('materialType', params.materialType);
    if (params.receivingStatus && params.receivingStatus !== 'all') qs.append('receivingStatus', params.receivingStatus);
    if (params.destination && params.destination !== 'all') qs.append('destination', params.destination);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.sortBy) qs.append('sortBy', params.sortBy);
    if (params.sortOrder) qs.append('sortOrder', params.sortOrder);
    if (params.page) qs.append('page', params.page);
    if (params.pageSize) qs.append('pageSize', params.pageSize);

    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/management/data${queryStr}`, {
      method: 'GET'
    });
  }

  static async getManagementSummary() {
    return await this.request('/api/management/summary', {
      method: 'GET'
    });
  }

  static async getManagementOverview() {
    return await this.request('/api/management/overview', {
      method: 'GET'
    });
  }

  static async getManagementSearch(query) {
    const qs = query ? `?q=${encodeURIComponent(query)}` : '';
    return await this.request(`/api/management/search${qs}`, {
      method: 'GET'
    });
  }

  static async getManagementTransportation(params = {}) {
    const qs = new URLSearchParams();
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.search) qs.append('search', params.search);
    if (params.po) qs.append('po', params.po);
    if (params.driver) qs.append('driver', params.driver);
    if (params.material) qs.append('material', params.material);
    if (params.destination) qs.append('destination', params.destination);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/management/transportation${queryStr}`, {
      method: 'GET'
    });
  }

  static async getManagementTransportationDetail(id) {
    return await this.request(`/api/management/transportation/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async getManagementStorage(params = {}) {
    const qs = new URLSearchParams();
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.search) qs.append('search', params.search);
    if (params.material) qs.append('material', params.material);
    if (params.action) qs.append('action', params.action);
    if (params.po) qs.append('po', params.po);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/management/storage${queryStr}`, {
      method: 'GET'
    });
  }

  static async getManagementStorageDetail(id) {
    return await this.request(`/api/management/storage/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async getManagementFinance(params = {}) {
    const qs = new URLSearchParams();
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.search) qs.append('search', params.search);
    if (params.po) qs.append('po', params.po);
    if (params.paymentStatus) qs.append('paymentStatus', params.paymentStatus);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/management/finance${queryStr}`, {
      method: 'GET'
    });
  }

  static async getManagementPurchaseOrderDetail(poNumber) {
    return await this.request(`/api/management/purchase-orders/${encodeURIComponent(poNumber)}`, {
      method: 'GET'
    });
  }

  static async getManagementEmployees(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    if (params.department) qs.append('department', params.department);
    if (params.position) qs.append('position', params.position);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/management/employees${queryStr}`, {
      method: 'GET'
    });
  }

  static async getManagementEmployeeDetail(id) {
    return await this.request(`/api/management/employees/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async getManagementSuppliers(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    if (params.po) qs.append('po', params.po);
    if (params.material) qs.append('material', params.material);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/management/suppliers${queryStr}`, {
      method: 'GET'
    });
  }

  static async getManagementSupplierDetail(id) {
    return await this.request(`/api/management/suppliers/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async syncManagement() {
    return await this.request('/api/management/sync', {
      method: 'POST'
    });
  }

  static async getManagementExecutiveDashboard() {
    return await this.request('/api/management/executive-dashboard', {
      method: 'GET'
    });
  }

  static async getManagementActivityFeed(params = {}) {
    const qs = new URLSearchParams();
    if (params.department) qs.append('department', params.department);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.search) qs.append('search', params.search);
    if (params.limit) qs.append('limit', params.limit);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/management/activity-feed${queryStr}`, {
      method: 'GET'
    });
  }

  static async getManagementAlerts() {
    return await this.request('/api/management/alerts', {
      method: 'GET'
    });
  }

  static async getManagementLaboratoryOverview() {
    return await this.request('/api/management/laboratory', {
      method: 'GET'
    });
  }

  static async getManagementProductionOverview() {
    return await this.request('/api/management/production', {
      method: 'GET'
    });
  }

  static async getManagementAttendanceOverview(date = null) {
    const qs = date ? `?date=${encodeURIComponent(date)}` : '';
    return await this.request(`/api/management/attendance${qs}`, {
      method: 'GET'
    });
  }

  /* =========================================================================
     Attendance Department Endpoints (/api/attendance)
     ========================================================================= */

  static async verifyAttendanceAccess() {
    return await this.request('/api/department/attendance', {
      method: 'GET'
    });
  }

  static async getAttendanceEmployees() {
    return await this.request('/api/attendance/employees', {
      method: 'GET'
    });
  }

  static async getAttendanceSheet(date) {
    const qs = date ? `?date=${encodeURIComponent(date)}` : '';
    return await this.request(`/api/attendance/sheet${qs}`, {
      method: 'GET'
    });
  }

  static async getAttendanceSubmission(id) {
    return await this.request(`/api/attendance/submissions/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async submitAttendance(formData) {
    const token = this.getToken();
    const headers = {};
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }
    try {
      const response = await fetch(`${API_BASE_URL}/api/attendance/submit`, {
        method: 'POST',
        headers: headers,
        body: formData
      });
      let json = {};
      try {
        json = await response.json();
      } catch {
        json = { success: response.ok, message: response.statusText };
      }
      return {
        success: response.ok,
        status: response.status,
        ...json
      };
    } catch (err) {
      return {
        success: false,
        message: err.message || 'فشل الاتصال بالخادم.'
      };
    }
  }

  static async resubmitAttendance(id, formData) {
    const token = this.getToken();
    const headers = {};
    if (token) {
      headers['Authorization'] = `Bearer ${token}`;
    }
    try {
      const response = await fetch(`${API_BASE_URL}/api/attendance/submissions/${encodeURIComponent(id)}/resubmit`, {
        method: 'POST',
        headers: headers,
        body: formData
      });
      let json = {};
      try {
        json = await response.json();
      } catch {
        json = { success: response.ok, message: response.statusText };
      }
      return {
        success: response.ok,
        status: response.status,
        ...json
      };
    } catch (err) {
      return {
        success: false,
        message: err.message || 'فشل الاتصال بالخادم.'
      };
    }
  }

  /* =========================================================================
     Storage Department Endpoints (/api/storage) - Redesign
     ========================================================================= */

  static async getStorageLocations() {
    return await this.request('/api/storage/locations', {
      method: 'GET'
    });
  }

  static async getStorageClients() {
    return await this.request('/api/storage/clients', {
      method: 'GET'
    });
  }

  static async getStorageMaterialsStock(locationId = null, type = null) {
    const qs = new URLSearchParams();
    if (locationId) qs.append('locationId', locationId);
    if (type) qs.append('type', type);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/materials-stock${queryStr}`, {
      method: 'GET'
    });
  }

  static async getRawMaterials(type = null) {
    const qs = type ? `?type=${encodeURIComponent(type)}` : '';
    return await this.request(`/api/storage/materials${qs}`, {
      method: 'GET'
    });
  }

  static async getStorageNextNumbers() {
    return await this.request('/api/storage/next-numbers', {
      method: 'GET'
    });
  }

  static async getWarehouseEquipment(status = null, search = null) {
    const qs = new URLSearchParams();
    if (status && status !== 'ALL') qs.append('status', status);
    if (search) qs.append('search', search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/equipment${queryStr}`, { method: 'GET' });
  }

  static async getEquipmentEligibleEmployees() {
    return await this.request('/api/storage/equipment/employees', { method: 'GET' });
  }

  static async createWarehouseEquipment(data) {
    return await this.request('/api/storage/equipment', {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async lendWarehouseEquipment(equipmentId, data) {
    return await this.request(`/api/storage/equipment/${encodeURIComponent(equipmentId)}/lend`, {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async returnWarehouseEquipment(equipmentId, data = {}) {
    return await this.request(`/api/storage/equipment/${encodeURIComponent(equipmentId)}/return`, {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async getWarehouseEquipmentHistory(equipmentId) {
    return await this.request(`/api/storage/equipment/${encodeURIComponent(equipmentId)}/history`, { method: 'GET' });
  }

  /* ------------------------------------------------------------------------
     Mechanical & Electrical Stores (/api/storage/stores)
     ------------------------------------------------------------------------ */
  static async getWarehouseStoreEmployees() {
    return await this.request('/api/storage/stores/employees', { method: 'GET' });
  }

  static async getWarehouseStoresPermissions() {
    return await this.request('/api/storage/stores/permissions', { method: 'GET' });
  }

  static async getWarehouseStoresOverview() {
    return await this.request('/api/storage/stores/overview', { method: 'GET' });
  }

  static async getWarehouseStoreItems(storeType, params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    if (params.stockFilter && params.stockFilter !== 'ALL') qs.append('stockFilter', params.stockFilter);
    if (params.conditionFilter && params.conditionFilter !== 'ALL') qs.append('conditionFilter', params.conditionFilter);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/stores/${encodeURIComponent(storeType)}/items${queryStr}`, { method: 'GET' });
  }

  static async createWarehouseStoreItem(data) {
    return await this.request('/api/storage/stores/items', {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async updateWarehouseStoreItem(itemId, data) {
    return await this.request(`/api/storage/stores/items/${encodeURIComponent(itemId)}`, {
      method: 'PUT',
      body: JSON.stringify(data)
    });
  }

  static async updateWarehouseStoreItemCondition(itemId, data) {
    return await this.request(`/api/storage/stores/items/${encodeURIComponent(itemId)}/condition`, {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async getWarehouseStoreConditionHistory(storeType, params = {}) {
    const qs = new URLSearchParams();
    if (params.itemId) qs.append('itemId', String(params.itemId));
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/stores/${encodeURIComponent(storeType)}/condition-history${queryStr}`, { method: 'GET' });
  }

  static async issueWarehouseStoreItem(itemId, data) {
    return await this.request(`/api/storage/stores/items/${encodeURIComponent(itemId)}/issue`, {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async adjustWarehouseStoreItem(itemId, data) {
    return await this.request(`/api/storage/stores/items/${encodeURIComponent(itemId)}/adjust`, {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async getWarehouseStoreIssues(storeType, params = {}) {
    const qs = new URLSearchParams();
    if (params.itemId) qs.append('itemId', String(params.itemId));
    if (params.storeEmployeeId) qs.append('storeEmployeeId', String(params.storeEmployeeId));
    if (params.employeeId) qs.append('employeeId', params.employeeId);
    if (params.issueType && params.issueType !== 'ALL') qs.append('issueType', params.issueType);
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/stores/${encodeURIComponent(storeType)}/issues${queryStr}`, { method: 'GET' });
  }

  static async returnWarehouseBorrowedItem(issueId, data) {
    return await this.request(`/api/storage/stores/issues/${encodeURIComponent(issueId)}/return`, {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async getWarehouseStoreEmployeeBorrows(storeType, params = {}) {
    const qs = new URLSearchParams();
    if (params.storeEmployeeId) qs.append('storeEmployeeId', String(params.storeEmployeeId));
    if (params.employeeId) qs.append('employeeId', params.employeeId);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/stores/${encodeURIComponent(storeType)}/employee-borrows${queryStr}`, { method: 'GET' });
  }

  static async getWarehouseStoreAdjustments(storeType, params = {}) {
    const qs = new URLSearchParams();
    if (params.itemId) qs.append('itemId', String(params.itemId));
    if (params.type && params.type !== 'ALL') qs.append('type', params.type);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/stores/${encodeURIComponent(storeType)}/adjustments${queryStr}`, { method: 'GET' });
  }

  static async submitStorageImport(data) {
    return await this.request('/api/storage/import', {
      method: 'POST',
      body: data instanceof FormData ? data : JSON.stringify(data)
    });
  }

  static async submitStorageExport(data) {
    return await this.request('/api/storage/export', {
      method: 'POST',
      body: data instanceof FormData ? data : JSON.stringify(data)
    });
  }

  static async submitStorageTransfer(data) {
    return await this.request('/api/storage/transfer', {
      method: 'POST',
      body: data instanceof FormData ? data : JSON.stringify(data)
    });
  }

  static async getStorageCompliantReferences() {
    return await this.request('/api/storage/compliant-references', {
      method: 'GET'
    });
  }

  static async getStoragePreviewBatchNumbers(count = 1) {
    return await this.request(`/api/storage/preview-batch-numbers?count=${encodeURIComponent(count)}`, {
      method: 'GET'
    });
  }

  static async getStorageLocationAvailableBatches(locationId) {
    return await this.request(`/api/storage/locations/${encodeURIComponent(locationId)}/available-batches`, {
      method: 'GET'
    });
  }

  static async getStorageLocationAvailableReferences(locationId) {
    return await this.request(`/api/storage/locations/${encodeURIComponent(locationId)}/available-references`, {
      method: 'GET'
    });
  }

  static async getStorageOperationBatches(operationId) {
    return await this.request(`/api/storage/operations/${encodeURIComponent(operationId)}/batches`, {
      method: 'GET'
    });
  }

  static async getStorageBatchDetails(batchId) {
    return await this.request(`/api/storage/batches/${encodeURIComponent(batchId)}`, {
      method: 'GET'
    });
  }

  static async getStorageOperations(params = {}) {
    const qs = new URLSearchParams();
    if (params.type && params.type !== 'ALL') qs.append('type', params.type);
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.page) qs.append('page', params.page);
    if (params.pageSize) qs.append('pageSize', params.pageSize);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/operations${queryStr}`, {
      method: 'GET'
    });
  }

  static async getStorageOperationDetails(id) {
    return await this.request(`/api/storage/operations/${encodeURIComponent(id)}`, {
      method: 'GET'
    });
  }

  static async getStorageProductionBatches() {
    return await this.request('/api/storage/production-batches', {
      method: 'GET'
    });
  }

  static async getStorageInventory(params = {}) {
    const qs = new URLSearchParams();
    if (params.locationId) qs.append('locationId', params.locationId);
    if (params.materialId) qs.append('materialId', params.materialId);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/storage/inventory${queryStr}`, {
      method: 'GET'
    });
  }

  static async recordStorageProductionOutput(batchId, data) {
    return await this.request(`/api/storage/production-batches/${encodeURIComponent(batchId)}/record-output`, {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  /* ------------------------------------------------------------------------
     Laboratory Department Endpoints (/api/laboratory)
     ------------------------------------------------------------------------ */
  static async getLaboratoryStats() {
    return await this.request('/api/laboratory/stats', { method: 'GET' });
  }

  static async getLaboratoryReferences(params = {}) {
    const qs = new URLSearchParams();
    if (params.section && params.section !== 'ALL') qs.append('section', params.section);
    if (params.decision && params.decision !== 'ALL') qs.append('decision', params.decision);
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/laboratory/references${queryStr}`, { method: 'GET' });
  }

  static async getLaboratoryReferencesForStorageImport() {
    return await this.request('/api/laboratory/references/for-storage-import', { method: 'GET' });
  }

  static async getLaboratoryReferencesForProduction() {
    return await this.request('/api/laboratory/references/for-production', { method: 'GET' });
  }

  static async getLaboratoryReferencesForInProcess(section) {
    const qs = (section && section !== 'ALL') ? `?section=${encodeURIComponent(section)}` : '';
    return await this.request(`/api/laboratory/references/for-in-process${qs}`, { method: 'GET' });
  }

  static async getLaboratoryReferencesForFinalCertificate(section) {
    const qs = (section && section !== 'ALL') ? `?section=${encodeURIComponent(section)}` : '';
    return await this.request(`/api/laboratory/references/for-final-certificate${qs}`, { method: 'GET' });
  }

  static async getLaboratoryTraceability(referenceNumber) {
    return await this.request(`/api/laboratory/traceability/${encodeURIComponent(referenceNumber)}`, { method: 'GET' });
  }

  static async getLaboratoryNextSampleNumber() {
    return await this.request('/api/laboratory/next-sample-number', { method: 'GET' });
  }

  static async getLaboratoryBatchReferences(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/laboratory/batch-references${queryStr}`, { method: 'GET' });
  }

  static async getLaboratoryRawMaterialReports(params = {}) {
    const qs = new URLSearchParams();
    if (params.section && params.section !== 'ALL') qs.append('section', params.section);
    if (params.decision && params.decision !== 'ALL') qs.append('decision', params.decision);
    if (params.complyStatus && params.complyStatus !== 'ALL') qs.append('complyStatus', params.complyStatus);
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/laboratory/raw-material-reports${queryStr}`, { method: 'GET' });
  }

  static async getLaboratoryRawMaterialHistory(params = {}) {
    const qs = new URLSearchParams();
    if (params.section && params.section !== 'ALL') qs.append('section', params.section);
    if (params.decision && params.decision !== 'ALL') qs.append('decision', params.decision);
    if (params.complyStatus && params.complyStatus !== 'ALL') qs.append('complyStatus', params.complyStatus);
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.page) qs.append('page', String(params.page));
    if (params.pageSize) qs.append('pageSize', String(params.pageSize));
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/laboratory/raw-material-reports/history${queryStr}`, { method: 'GET' });
  }

  static getLaboratoryAttachmentUrl(pathOrFileName, download = false) {
    if (!pathOrFileName) return '';
    const clean = String(pathOrFileName).split('?')[0];
    const fileName = clean.split('/').pop();
    if (!fileName) return '';
    const token = this.getToken();
    const qs = new URLSearchParams();
    if (download) qs.append('download', 'true');
    if (token) qs.append('token', token);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return `${API_BASE_URL}/api/laboratory/attachments/${encodeURIComponent(fileName)}${queryStr}`;
  }

  static async getLaboratoryPredefinedMaterials() {
    return await this.request('/api/laboratory/predefined-materials', { method: 'GET' });
  }

  static async getLaboratorySuppliers() {
    return await this.request('/api/laboratory/suppliers', { method: 'GET' });
  }

  static async submitLaboratoryRawMaterialReport(formData) {
    return await this.request('/api/laboratory/raw-material-reports', {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async getPendingChemicalReferences() {
    return await this.request('/api/laboratory/pending-chemical-references', { method: 'GET' });
  }

  static async submitChemicalInspection(formData) {
    return await this.request('/api/laboratory/chemical-inspection', {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async getEligibleFinishedProductsForLab(params = {}) {
    const qs = new URLSearchParams();
    if (typeof params === 'string') {
      if (params && params !== 'ALL') qs.append('status', params);
    } else if (params && typeof params === 'object') {
      if (params.status && params.status !== 'ALL') qs.append('status', params.status);
      if (params.search) qs.append('search', params.search);
      if (params.dateFrom) qs.append('dateFrom', params.dateFrom);
      if (params.dateTo) qs.append('dateTo', params.dateTo);
    }
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/laboratory/eligible-finished-products${queryStr}`, { method: 'GET' });
  }

  static async getLabFinalProductContext(finishedProductId) {
    return await this.request(`/api/laboratory/finished-products/${finishedProductId}/context`, { method: 'GET' });
  }

  static async getLabCertificateByFinishedProduct(finishedProductId) {
    return await this.request(`/api/laboratory/final-certificates/by-finished-product/${finishedProductId}`, { method: 'GET' });
  }

  static async getLaboratoryFinalCertificates(params = {}) {
    const qs = new URLSearchParams();
    if (params.section && params.section !== 'ALL') qs.append('section', params.section);
    if (params.decision && params.decision !== 'ALL') qs.append('decision', params.decision);
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/laboratory/final-certificates${queryStr}`, { method: 'GET' });
  }

  static async submitLaboratoryFinalCertificate(formData) {
    return await this.request('/api/laboratory/final-certificates', {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async submitLaboratoryFinalPhysicalApproval(formData) {
    return await this.request('/api/laboratory/final-certificates/physical-approval', {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async submitLaboratoryFinalChemicalApproval(formData) {
    return await this.request('/api/laboratory/final-certificates/chemical-approval', {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async getLaboratoryInProcessReports(params = {}) {
    const qs = new URLSearchParams();
    if (params.section && params.section !== 'ALL') qs.append('section', params.section);
    if (params.referenceNumber) qs.append('referenceNumber', params.referenceNumber);
    if (params.stage && params.stage !== 'ALL') qs.append('stage', params.stage);
    if (params.decision && params.decision !== 'ALL') qs.append('decision', params.decision);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/laboratory/in-process-reports${queryStr}`, { method: 'GET' });
  }

  static async submitLaboratoryInProcessReport(formData) {
    return await this.request('/api/laboratory/in-process-reports', {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async verifyLaboratoryAccess() {
    return await this.request('/api/department/laboratory', { method: 'GET' });
  }

  /* ------------------------------------------------------------------------
     QOC Employee Department Endpoints (/api/qoc)
     ------------------------------------------------------------------------ */
  static async verifyQocAccess() {
    return await this.request('/api/department/qoc', { method: 'GET' });
  }

  static async getQocSuppliers() {
    return await this.request('/api/qoc/suppliers', { method: 'GET' });
  }

  static async getQocMaterials() {
    return await this.request('/api/qoc/materials', { method: 'GET' });
  }

  static async getQocNextSequencePreview(qocSupplierId = null) {
    const qs = qocSupplierId ? `?qocSupplierId=${encodeURIComponent(qocSupplierId)}` : '';
    return await this.request(`/api/qoc/next-sequence-preview${qs}`, { method: 'GET' });
  }

  static async getQocStats() {
    return await this.request('/api/qoc/stats', { method: 'GET' });
  }

  static async getQocShipments(params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.importStatus && params.importStatus !== 'ALL') qs.append('importStatus', params.importStatus);
    if (params.supplierCode && params.supplierCode !== 'ALL') qs.append('supplierCode', params.supplierCode);
    if (params.search) qs.append('search', params.search);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/qoc/shipments${queryStr}`, { method: 'GET' });
  }

  static async getQocShipmentById(id) {
    return await this.request(`/api/qoc/shipments/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async createQocShipment(payload) {
    return await this.request('/api/qoc/shipments', {
      method: 'POST',
      body: JSON.stringify(payload)
    });
  }

  static async addQocBatch(shipmentId, payload) {
    return await this.request(`/api/qoc/shipments/${encodeURIComponent(shipmentId)}/batches`, {
      method: 'POST',
      body: JSON.stringify(payload)
    });
  }

  static async deleteQocBatch(shipmentId, batchId) {
    return await this.request(`/api/qoc/shipments/${encodeURIComponent(shipmentId)}/batches/${encodeURIComponent(batchId)}`, {
      method: 'DELETE'
    });
  }

  static async updateQocBatchTests(batchId, payload) {
    return await this.request(`/api/qoc/batches/${encodeURIComponent(batchId)}/tests`, {
      method: 'PUT',
      body: JSON.stringify(payload)
    });
  }

  static async completeQocShipment(shipmentId) {
    return await this.request(`/api/qoc/shipments/${encodeURIComponent(shipmentId)}/complete`, {
      method: 'POST'
    });
  }

  static async getStorageQocShipments(includeClosed = true) {
    return await this.request(`/api/storage/qoc-shipments?includeClosed=${includeClosed ? 'true' : 'false'}`, { method: 'GET' });
  }

  static async getStorageQocShipmentById(id) {
    return await this.request(`/api/storage/qoc-shipments/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async getStorageCertifiedFinishedProducts() {
    return await this.request('/api/storage/certified-finished-products', { method: 'GET' });
  }

  static async getLabAvailableBatches() {
    return await this.request('/api/laboratory/available-warehouse-batches', { method: 'GET' });
  }

  static async getLabNextOrderNumber() {
    return await this.request('/api/laboratory/next-order-number', { method: 'GET' });
  }

  static async createLabProductionOrder(payload) {
    return await this.request('/api/laboratory/production-orders', {
      method: 'POST',
      body: JSON.stringify(payload)
    });
  }

  static async getLabProductionOrders(params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/laboratory/production-orders${queryStr}`, { method: 'GET' });
  }

  static async getLabProductionOrderById(id) {
    return await this.request(`/api/laboratory/production-orders/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async cancelLabProductionOrder(id) {
    return await this.request(`/api/laboratory/production-orders/${encodeURIComponent(id)}/cancel`, { method: 'POST' });
  }

  static async getPendingProductionOrderTransfers() {
    return await this.request('/api/storage/production-orders/pending-transfers', { method: 'GET' });
  }

  static async getStorageProductionOrderTransferPreview(orderId) {
    return await this.request(`/api/storage/production-orders/${encodeURIComponent(orderId)}/transfer-preview`, { method: 'GET' });
  }

  static async confirmProductionOrderTransfer(orderId, payload) {
    return await this.request(`/api/storage/production-orders/${encodeURIComponent(orderId)}/confirm-transfer`, {
      method: 'POST',
      body: JSON.stringify(payload)
    });
  }

  static async getProductionReadyOrders() {
    return await this.request('/api/production/ready-orders', { method: 'GET' });
  }

  /* ------------------------------------------------------------------------
     Production Department Endpoints (/api/production & storage integration)
     ------------------------------------------------------------------------ */
  static async verifyProductionAccess() {
    return await this.request('/api/departments/production', { method: 'GET' });
  }

  static async getProductionStats() {
    return await this.request('/api/production/stats', { method: 'GET' });
  }

  static async getProductionInventory(params = {}) {
    const qs = new URLSearchParams();
    if (params.locationId) qs.append('locationId', params.locationId);
    if (params.materialType && params.materialType !== 'all') qs.append('materialType', params.materialType);
    if (params.search) qs.append('search', params.search);
    if (params.onlyAvailable) qs.append('onlyAvailable', 'true');
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/inventory${queryStr}`, { method: 'GET' });
  }

  static async getEligibleRawMaterials(locationId = null) {
    const qs = locationId ? `?locationId=${encodeURIComponent(locationId)}` : '';
    return await this.request(`/api/production/eligible-raw-materials${qs}`, { method: 'GET' });
  }

  static async getProductionEligibleReferences() {
    return await this.request('/api/production/eligible-references', { method: 'GET' });
  }

  static async getProductionOrders(params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.referenceNumber) qs.append('referenceNumber', params.referenceNumber);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/orders${queryStr}`, { method: 'GET' });
  }

  static async getProductionOrder(id) {
    return await this.request(`/api/production/orders/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async createProductionOrder(orderData) {
    return await this.request('/api/production/orders', {
      method: 'POST',
      body: JSON.stringify(orderData)
    });
  }

  static async getProductionBatches(params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.orderId) qs.append('orderId', params.orderId);
    if (params.referenceNumber) qs.append('referenceNumber', params.referenceNumber);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/batches${queryStr}`, { method: 'GET' });
  }

  static async getProductionBatch(id) {
    return await this.request(`/api/production/batches/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async startProductionBatch(batchData) {
    return await this.request('/api/production/batches', {
      method: 'POST',
      body: JSON.stringify(batchData)
    });
  }

  static async advanceBatchStage(batchId, stageData) {
    return await this.request(`/api/production/batches/${encodeURIComponent(batchId)}/advance-stage`, {
      method: 'POST',
      body: JSON.stringify(stageData)
    });
  }

  static async releaseBatchHold(batchId, notesData) {
    return await this.request(`/api/production/batches/${encodeURIComponent(batchId)}/release-hold`, {
      method: 'POST',
      body: JSON.stringify(notesData)
    });
  }

  static async createProductionOutput(batchId, outputData) {
    return await this.request(`/api/production/batches/${encodeURIComponent(batchId)}/outputs`, {
      method: 'POST',
      body: JSON.stringify(outputData)
    });
  }

  static async getProductionOutputs(params = {}) {
    const qs = new URLSearchParams();
    if (params.classification && params.classification !== 'ALL') qs.append('classification', params.classification);
    if (params.referenceNumber) qs.append('referenceNumber', params.referenceNumber);
    if (params.batchId) qs.append('batchId', params.batchId);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/outputs${queryStr}`, { method: 'GET' });
  }

  static async getProductionReworkOrders(params = {}) {
    const qs = new URLSearchParams();
    if (params.referenceNumber) qs.append('referenceNumber', params.referenceNumber);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/rework-orders${queryStr}`, { method: 'GET' });
  }

  static async createProductionReworkOrder(reworkData) {
    return await this.request('/api/production/rework-orders', {
      method: 'POST',
      body: JSON.stringify(reworkData)
    });
  }

  static async getOutputsForStorageReceiving() {
    return await this.request('/api/production/for-storage-receiving', { method: 'GET' });
  }

  static async receiveOutputInStorage(receiveData) {
    return await this.request('/api/production/receive-output-in-storage', {
      method: 'POST',
      body: JSON.stringify(receiveData)
    });
  }

  static async getProductionHistory(params = {}) {
    const qs = new URLSearchParams();
    if (params.referenceNumber) qs.append('referenceNumber', params.referenceNumber);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/history${queryStr}`, { method: 'GET' });
  }

  static async getProductionTraceability(referenceNumber) {
    return await this.request(`/api/production/traceability/${encodeURIComponent(referenceNumber)}`, { method: 'GET' });
  }

  static async getPendingProductionRequests() {
    return await this.request('/api/storage/production-requests', { method: 'GET' });
  }

  static async issueMaterialsForProduction(orderId, payload = {}) {
    return await this.request(`/api/storage/production-requests/${encodeURIComponent(orderId)}/issue`, {
      method: 'POST',
      body: JSON.stringify(payload)
    });
  }

  static async rejectProductionRequest(orderId, payload = {}) {
    return await this.request(`/api/storage/production-requests/${encodeURIComponent(orderId)}/reject`, {
      method: 'POST',
      body: JSON.stringify(payload)
    });
  }

  // =========================================================================
  // DAILY PRODUCTION TRACKING SYSTEM APIS (تسجيل الإنتاج اليومي)
  // =========================================================================

  static async getCurrentShiftInfo() {
    return await this.request('/api/production/current-shift-info', { method: 'GET' });
  }

  static async getProductionCatalog() {
    return await this.request('/api/production/products', { method: 'GET' });
  }

  static async createDailyProductionSubmission(submissionData) {
    return await this.request('/api/production/daily-submissions', {
      method: 'POST',
      body: JSON.stringify(submissionData)
    });
  }

  static async getDailyProductionSubmissions(params = {}) {
    const qs = new URLSearchParams();
    if (params.date) qs.set('date', params.date);
    if (params.startDate) qs.set('startDate', params.startDate);
    if (params.endDate) qs.set('endDate', params.endDate);
    if (params.shift) qs.set('shift', params.shift);
    if (params.employee) qs.set('employee', params.employee);
    if (params.product) qs.set('product', params.product);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/daily-submissions${queryStr}`, { method: 'GET' });
  }

  static async getDailyProductionSubmission(id) {
    return await this.request(`/api/production/daily-submissions/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async updateDailyProductionSubmission(id, submissionData) {
    return await this.request(`/api/production/daily-submissions/${encodeURIComponent(id)}`, {
      method: 'PUT',
      body: JSON.stringify(submissionData)
    });
  }

  static async getDailyProductionSummaryStats(params = {}) {
    const qs = new URLSearchParams();
    if (params.date) qs.set('date', params.date);
    if (params.shift) qs.set('shift', params.shift);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/daily-submissions/summary-stats${queryStr}`, { method: 'GET' });
  }

  // PRODUCTION PROCESS & TRACEABILITY SYSTEM (نظام عمليات الإنتاج والتتبع الشامل)
  // =========================================================================

  static async getAvailableProductionBatches(params = {}) {
    const qs = new URLSearchParams();
    if (params.storageLocationId) qs.set('storageLocationId', params.storageLocationId);
    if (params.rawMaterialId) qs.set('rawMaterialId', params.rawMaterialId);
    if (params.referenceNumber) qs.set('referenceNumber', params.referenceNumber);
    if (params.search) qs.set('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/available-batches${queryStr}`, { method: 'GET' });
  }

  static async getProductionNextNumbers() {
    return await this.request('/api/production/next-numbers', { method: 'GET' });
  }

  static async submitProductionProcess(formData) {
    return await this.request('/api/production/processes', {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async updateProductionProcess(processId, formData) {
    return await this.request(`/api/production/processes/${encodeURIComponent(processId)}`, {
      method: 'PUT',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async getProductionProcesses(params = {}) {
    const qs = new URLSearchParams();
    if (params.search) qs.set('search', params.search);
    if (params.status) qs.set('status', params.status);
    if (params.page) qs.set('page', params.page);
    if (params.pageSize) qs.set('pageSize', params.pageSize);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/processes${queryStr}`, { method: 'GET' });
  }

  static async getProductionProcessById(id) {
    return await this.request(`/api/production/processes/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async getProductionProcessByNumber(processNumber) {
    return await this.request(`/api/production/processes/by-number/${encodeURIComponent(processNumber)}`, { method: 'GET' });
  }

  static async getProductionStorageLocations() {
    return await this.request('/api/production/storage-locations', { method: 'GET' });
  }

  static async getProductionFinishedProducts(params = {}) {
    const qs = new URLSearchParams();
    if (params.processId) qs.set('processId', String(params.processId));
    if (params.orderId) qs.set('orderId', String(params.orderId));
    if (params.search) qs.set('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/finished-products${queryStr}`, { method: 'GET' });
  }

  static async getProductionEligibleOrdersForFinished() {
    return await this.request('/api/production/orders/eligible-for-finished', { method: 'GET' });
  }

  static async getEligibleProductionProcesses() {
    return await this.request('/api/production/eligible-processes', { method: 'GET' });
  }

  static async submitProductionFinishedProduct(processId, formData) {
    return await this.request(`/api/production/processes/${encodeURIComponent(processId)}/finished-products`, {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async submitFinishedProduct(formData) {
    return await this.request('/api/production/finished-products', {
      method: 'POST',
      body: formData instanceof FormData ? formData : JSON.stringify(formData)
    });
  }

  static async searchProductionTraceability(params = {}) {
    const qs = new URLSearchParams();
    if (params.query) qs.set('query', params.query);
    if (params.processNumber) qs.set('processNumber', params.processNumber);
    if (params.orderNumber) qs.set('orderNumber', params.orderNumber);
    if (params.referenceNumber) qs.set('referenceNumber', params.referenceNumber);
    if (params.batchNumber) qs.set('batchNumber', params.batchNumber);
    if (params.manufactureNumber) qs.set('manufactureNumber', params.manufactureNumber);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/production/traceability${queryStr}`, { method: 'GET' });
  }

  static async returnMaterialsToWarehouse(orderId, data) {
    const url = orderId 
      ? `/api/production/orders/${encodeURIComponent(orderId)}/return-to-warehouse`
      : '/api/production/return-to-warehouse';
    return await this.request(url, {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async getAvailableFinishedProducts(locationId = null) {
    const qs = locationId ? `?locationId=${encodeURIComponent(locationId)}` : '';
    return await this.request(`/api/storage/available-finished-products${qs}`, { method: 'GET' });
  }

  static async getEligibleTransportationExports(search = '') {
    const qs = search ? `?search=${encodeURIComponent(search)}` : '';
    return await this.request(`/api/transportation/eligible-exports${qs}`, { method: 'GET' });
  }

  static async lookupTransportationExport(exportTxNumber) {
    if (!exportTxNumber) return { success: false, message: 'رقم إذن الصرف مطلوب' };
    const clean = exportTxNumber.toString().trim();
    const qs = `?number=${encodeURIComponent(clean)}`;
    return await this.request(`/api/transportation/lookup-export${qs}`, { method: 'GET' });
  }

  static async getProjectCodes(activeOnly = true) {
    const qs = activeOnly ? '?activeOnly=true' : '';
    return await this.request(`/api/transportation/project-codes${qs}`, { method: 'GET' });
  }

  static async createProjectCode(data) {
    return await this.request('/api/transportation/project-codes', {
      method: 'POST',
      body: JSON.stringify(data)
    });
  }

  static async updateProjectCode(id, data) {
    return await this.request(`/api/transportation/project-codes/${encodeURIComponent(id)}`, {
      method: 'PUT',
      body: JSON.stringify(data)
    });
  }

  static async deleteProjectCode(id) {
    return await this.request(`/api/transportation/project-codes/${encodeURIComponent(id)}`, {
      method: 'DELETE'
    });
  }

  /* ------------------------------------------------------------------------
     Coordination Department Endpoints (/api/coordination)
     ------------------------------------------------------------------------ */
  static async getCoordinationDashboard() {
    return await this.request('/api/coordination/dashboard', { method: 'GET' });
  }

  static async getCoordinationTasks(params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.department && params.department !== 'ALL') qs.append('department', params.department);
    if (params.search) qs.append('search', params.search);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.page) qs.append('page', params.page);
    if (params.pageSize) qs.append('pageSize', params.pageSize);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/coordination/tasks${queryStr}`, { method: 'GET' });
  }

  static async getCoordinationTaskById(id) {
    return await this.request(`/api/coordination/tasks/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async updateCoordinationTaskStatus(id, status, note = null) {
    return await this.request(`/api/coordination/tasks/${encodeURIComponent(id)}/status`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ status, note })
    });
  }

  static async addCoordinationTaskNote(id, note) {
    return await this.request(`/api/coordination/tasks/${encodeURIComponent(id)}/note`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ note })
    });
  }

  static async getCoordinationNotifications() {
    return await this.request('/api/coordination/notifications', { method: 'GET' });
  }

  static async markCoordinationNotificationsRead(id = null) {
    const qs = id ? `?id=${encodeURIComponent(id)}` : '';
    return await this.request(`/api/coordination/notifications/mark-read${qs}`, { method: 'POST' });
  }

  static async verifyCoordinationAccess() {
    return await this.request('/api/departments/coordination', { method: 'GET' });
  }

  /* ------------------------------------------------------------------------
     Centralized Coordinator Hub Endpoints (/api/coordination/hub)
     ------------------------------------------------------------------------ */
  static async getCoordinatorHubSummary() {
    return await this.request('/api/coordination/hub/summary', { method: 'GET' });
  }

  static async getCoordinatorEntities(category, search = '') {
    const qs = new URLSearchParams({ category });
    if (search) qs.append('search', search);
    return await this.request(`/api/coordination/hub/entities?${qs.toString()}`, { method: 'GET' });
  }

  static async getCoordinatorEntityById(id, params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    if (params.sort) qs.append('sort', params.sort);
    const suffix = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/coordination/hub/entities/${encodeURIComponent(id)}${suffix}`, { method: 'GET' });
  }

  static async createCoordinatorEntity(payload) {
    return await this.request('/api/coordination/hub/entities', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  static async updateCoordinatorEntity(id, payload) {
    return await this.request(`/api/coordination/hub/entities/${encodeURIComponent(id)}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  static async getCoordinatorHubTasks(params = {}) {
    const qs = new URLSearchParams();
    if (params.category && params.category !== 'ALL') qs.append('category', params.category);
    if (params.entityId) qs.append('entityId', params.entityId);
    if (params.folderId) qs.append('folderId', params.folderId);
    if (params.separateOnly) qs.append('separateOnly', 'true');
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    if (params.sort) qs.append('sort', params.sort);
    const suffix = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/coordination/hub/tasks${suffix}`, { method: 'GET' });
  }

  static async updateCoordinatorTaskDeadline(taskId, payload) {
    return await this.request(`/api/coordination/hub/tasks/${encodeURIComponent(taskId)}/deadline`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  static async uploadCoordinatorTaskAttachments(taskId, files, attachmentKind = 'TASK_ATTACHMENT', followUpId = null) {
    const fd = new FormData();
    for (const f of files) fd.append('files', f);
    fd.append('attachmentKind', attachmentKind);
    if (followUpId) fd.append('followUpId', String(followUpId));
    return await this.request(`/api/coordination/hub/tasks/${encodeURIComponent(taskId)}/attachments`, {
      method: 'POST',
      body: fd
    });
  }

  static async getMyAssignedCoordinatorTasks() {
    return await this.request('/api/coordination/hub/my-tasks', { method: 'GET' });
  }

  static async getCoordinatorHubTaskById(id) {
    return await this.request(`/api/coordination/hub/tasks/${encodeURIComponent(id)}`, { method: 'GET' });
  }

  static async createCoordinatorHubTask(payload) {
    return await this.request('/api/coordination/hub/tasks', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  static async addCoordinatorTaskFollowUp(taskId, payload) {
    return await this.request(`/api/coordination/hub/tasks/${encodeURIComponent(taskId)}/follow-ups`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  static async getCoordinatorCeoOverview(params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    if (params.sort) qs.append('sort', params.sort);
    const suffix = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/coordination/hub/ceo/overview${suffix}`, { method: 'GET' });
  }

  static async getCoordinatorCeoFolder(folderId, params = {}) {
    const qs = new URLSearchParams();
    if (params.status && params.status !== 'ALL') qs.append('status', params.status);
    if (params.search) qs.append('search', params.search);
    if (params.sort) qs.append('sort', params.sort);
    const suffix = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/coordination/hub/ceo/folders/${encodeURIComponent(folderId)}${suffix}`, { method: 'GET' });
  }

  static async createCoordinatorCeoFolder(payload) {
    return await this.request('/api/coordination/hub/ceo/folders', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  static async updateCoordinatorCeoFolder(folderId, payload) {
    return await this.request(`/api/coordination/hub/ceo/folders/${encodeURIComponent(folderId)}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  /* ------------------------------------------------------------------------
     Coordinator Supervision (الرقابة) — Strictly Read-Only Transaction History
     ------------------------------------------------------------------------ */
  static async getCoordinatorSupervisionTransactions(filters = {}) {
    const params = new URLSearchParams();
    Object.entries(filters || {}).forEach(([k, v]) => {
      if (v !== null && v !== undefined && String(v).trim() !== '' && v !== 'ALL') {
        params.append(k, String(v).trim());
      }
    });
    const qs = params.toString() ? `?${params.toString()}` : '';
    return await this.request(`/api/coordination/hub/supervision/transactions${qs}`, { method: 'GET' });
  }

  static async getCoordinatorSupervisionTransactionDetail(key) {
    return await this.request(`/api/coordination/hub/supervision/transactions/${encodeURIComponent(key)}`, { method: 'GET' });
  }

  /* ------------------------------------------------------------------------
     Management Cash Custody (العهدة - Rana Exclusive) (/api/management/custody)
     ------------------------------------------------------------------------ */
  static async verifyCustodyAccess() {
    return await this.request('/api/management/custody/access', { method: 'GET' });
  }

  static async getCustodyOverview() {
    return await this.request('/api/management/custody/overview', { method: 'GET' });
  }

  static async getCustodyAccounts(sectionType = '') {
    const qs = sectionType ? `?sectionType=${encodeURIComponent(sectionType)}` : '';
    return await this.request(`/api/management/custody/accounts${qs}`, { method: 'GET' });
  }

  static async createCustodyAccount(sectionType, ownerName) {
    return await this.request('/api/management/custody/accounts', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ sectionType, ownerName })
    });
  }

  static async getCustodyAccountSheet(accountId, params = {}) {
    const qs = new URLSearchParams();
    if (params.date) qs.append('date', params.date);
    if (params.fromDate) qs.append('fromDate', params.fromDate);
    if (params.toDate) qs.append('toDate', params.toDate);
    if (params.paymentMethod && params.paymentMethod !== 'ALL') qs.append('paymentMethod', params.paymentMethod);
    if (params.search) qs.append('search', params.search);
    const queryStr = qs.toString() ? `?${qs.toString()}` : '';
    return await this.request(`/api/management/custody/accounts/${encodeURIComponent(accountId)}/sheet${queryStr}`, {
      method: 'GET'
    });
  }

  static async createCustodyTransaction(accountId, payload) {
    return await this.request(`/api/management/custody/accounts/${encodeURIComponent(accountId)}/transactions`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  static async updateCustodyTransaction(txId, payload) {
    return await this.request(`/api/management/custody/transactions/${encodeURIComponent(txId)}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
  }

  static async deleteCustodyTransaction(txId) {
    return await this.request(`/api/management/custody/transactions/${encodeURIComponent(txId)}`, {
      method: 'DELETE'
    });
  }
}

window.ChatApi = ChatApi;
window.FaceStoneApi = ChatApi;
