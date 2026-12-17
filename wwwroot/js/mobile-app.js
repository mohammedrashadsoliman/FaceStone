/* ==========================================================================
   FACESTONE MOBILE APPLICATION CONTROLLER (PWA)
   Service Worker Registration, Bottom Navigation, Touch Gestures, Camera & Install Prompt
   ========================================================================== */

(function () {
  'use strict';
  let globalCapturedPrompt = null;
  window.addEventListener('beforeinstallprompt', (e) => {
    e.preventDefault();
    globalCapturedPrompt = e;
    console.log('[FaceStone PWA] Captured beforeinstallprompt event. Ready for user-initiated install.');
    if (window.FaceStoneMobileApp) {
      window.FaceStoneMobileApp.deferredInstallPrompt = e;
      if (!sessionStorage.getItem('fs_pwa_banner_dismissed') && window.FaceStoneMobileApp.installBanner) {
        window.FaceStoneMobileApp.installBanner.classList.add('visible');
      }
    }
  });

  class FaceStoneMobileApp {
    static init() {
      this.deferredInstallPrompt = null;
      this.activeView = 'departments';
      this.swRegistration = null;
      this.isCheckingUpdate = false;
      this.isReloading = false;
      this.pendingUserUpdateReload = false;

      this.registerServiceWorker();
      this.bindDomElements();
      this.bindEvents();
      this.initNetworkStatus();
      this.initInstallPrompt();
      this.initCameraCapture();
      this.initAppUpdateSupport();

      // Sync initial state
      this.syncActiveViewFromLocation();
      this.syncUserBadge();
    }

    static bindDomElements() {
      // Top App Bar
      this.appBar = document.getElementById('fs-mobile-appbar');
      this.appBarTitle = document.getElementById('fs-appbar-title');
      this.appBarSubtitle = document.getElementById('fs-appbar-subtitle');
      this.appBarAvatarBtn = document.getElementById('fs-appbar-avatar-btn');
      this.appBarConnPill = document.getElementById('fs-appbar-conn-pill');
      this.appBarConnText = document.getElementById('fs-appbar-conn-text');

      // Bottom Nav
      this.bottomNav = document.getElementById('fs-mobile-bottom-nav');
      this.navDepts = document.getElementById('fs-nav-depts');
      this.navChat = document.getElementById('fs-nav-chat');
      this.navTrans = document.getElementById('fs-nav-trans');
      this.navStorage = document.getElementById('fs-nav-storage');
      this.navFinance = document.getElementById('fs-nav-finance');
      this.navMgmt = document.getElementById('fs-nav-mgmt');
      this.chatBadge = document.getElementById('fs-chat-badge');

      // Profile Sheet
      this.profileBackdrop = document.getElementById('fs-profile-sheet-backdrop');
      this.sheetAvatar = document.getElementById('fs-sheet-avatar');
      this.sheetUserName = document.getElementById('fs-sheet-user-name');
      this.sheetUserRole = document.getElementById('fs-sheet-user-role');
      this.sheetInstallBtn = document.getElementById('fs-sheet-install-btn');
      this.sheetLogoutBtn = document.getElementById('fs-sheet-logout-btn');

      // Offline & Install Banners
      this.offlineBanner = document.getElementById('fs-offline-banner');
      this.installBanner = document.getElementById('fs-pwa-install-banner');
      this.bannerInstallBtn = document.getElementById('fs-banner-install-btn');
      this.bannerDismissBtn = document.getElementById('fs-banner-dismiss-btn');

      // Camera input
      this.cameraInput = document.getElementById('fs-mobile-camera-input');
      this.cameraBtn = document.getElementById('fs-mobile-camera-btn');

      // Global Website Refresh (Departments Page)
      this.refreshBtn = document.getElementById('btn-global-app-refresh');
      this.versionBadge = document.getElementById('dept-app-version-badge');
      this.refreshStatusEl = document.getElementById('dept-refresh-status');
    }

    static bindEvents() {
      // Bottom Nav item clicks
      this.navDepts?.addEventListener('click', (e) => {
        e.preventDefault();
        this.setActiveNav('departments');
        if (window.ChatApp) window.ChatApp.backToDepartments();
      });

      this.navChat?.addEventListener('click', (e) => {
        e.preventDefault();
        this.setActiveNav('chat');
        if (window.ChatApp) window.ChatApp.enterFinanceChat();
      });

      this.navTrans?.addEventListener('click', (e) => {
        e.preventDefault();
        this.setActiveNav('transportation');
        if (window.ChatApp) window.ChatApp.enterDepartment('transportation');
      });

      this.navStorage?.addEventListener('click', (e) => {
        e.preventDefault();
        this.setActiveNav('storage');
        if (window.ChatApp) window.ChatApp.enterDepartment('storage');
      });

      this.navFinance?.addEventListener('click', (e) => {
        e.preventDefault();
        this.setActiveNav('finance');
        if (window.ChatApp) window.ChatApp.enterDepartment('finance');
      });

      this.navMgmt?.addEventListener('click', (e) => {
        e.preventDefault();
        this.setActiveNav('management');
        if (window.ChatApp) window.ChatApp.enterDepartment('management');
      });

      // App Bar Avatar -> Open Profile Sheet
      this.appBarAvatarBtn?.addEventListener('click', () => {
        this.openProfileSheet();
      });

      // Profile Sheet Backdrop Click -> Close
      this.profileBackdrop?.addEventListener('click', (e) => {
        if (e.target === this.profileBackdrop) {
          this.closeProfileSheet();
        }
      });

      // Profile Sheet Logout
      this.sheetLogoutBtn?.addEventListener('click', () => {
        this.closeProfileSheet();
        if (window.ChatApp) window.ChatApp.logout();
      });

      // Profile Sheet Install Action
      this.sheetInstallBtn?.addEventListener('click', () => {
        this.closeProfileSheet();
        this.triggerInstall();
      });

      // Global Refresh button on Departments Page (available to all authenticated users/roles)
      this.refreshBtn?.addEventListener('click', (e) => {
        e.preventDefault();
        this.checkForAppUpdates(true);
      });

      // Listen for view changes from ChatApp
      document.addEventListener('chat:view:changed', (e) => {
        if (e.detail && e.detail.view) {
          this.setActiveNav(e.detail.view);
          this.syncUserBadge(e.detail.user);
        }
      });

      // Listen for SignalR connection status changes
      window.addEventListener('chat:connection:status', (e) => {
        this.updateConnectionStatus(e.detail?.status || 'disconnected');
      });
      window.addEventListener('realtime:status', (e) => {
        this.updateConnectionStatus(e.detail?.state || 'disconnected');
      });

      // Listen for unread chat updates
      window.addEventListener('chat:unread:updated', (e) => {
        const count = e.detail?.count || 0;
        if (this.chatBadge) {
          this.chatBadge.textContent = count > 99 ? '99+' : count;
          this.chatBadge.classList.toggle('visible', count > 0);
        }
      });

      // Window route popstate
      window.addEventListener('popstate', () => {
        this.syncActiveViewFromLocation();
      });
    }

    static registerServiceWorker() {
      if (!('serviceWorker' in navigator)) return;

      const doRegister = () => {
        const hadController = Boolean(navigator.serviceWorker.controller);

        navigator.serviceWorker.register('/sw.js', { updateViaCache: 'none' })
          .then((reg) => {
            this.swRegistration = reg;
            console.log('[FaceStone PWA] Service Worker registered with scope:', reg.scope);

            if (reg.waiting && navigator.serviceWorker.controller) {
              console.log('[FaceStone PWA] Waiting service worker detected.');
            }

            reg.addEventListener('updatefound', () => {
              const installing = reg.installing;
              if (installing) {
                installing.addEventListener('statechange', () => {
                  if (installing.state === 'installed' && navigator.serviceWorker.controller) {
                    console.log('[FaceStone PWA] New update available.');
                    if (!this.isCheckingUpdate) {
                      this.setRefreshStatus('يوجد تحديث جديد، جاري التحديث...', 'warning');
                    }
                  }
                });
              }
            });
          })
          .catch((err) => {
            console.warn('[FaceStone PWA] Service Worker registration failed:', err);
          });

        // Handle controllerchange safely with strict single-reload guard (prevents infinite reload loops)
        navigator.serviceWorker.addEventListener('controllerchange', () => {
          const userRequested = this.pendingUserUpdateReload || sessionStorage.getItem('fs_expect_sw_reload') === '1';
          if (hadController && userRequested) {
            this.safeReloadOnce();
          }
        });

        // Listen for SW messages (cache refresh / new version broadcasts)
        navigator.serviceWorker.addEventListener('message', (event) => {
          const payload = event.data || {};
          if (payload.type === 'SW_ACTIVATED' && payload.version && this.versionBadge) {
            this.versionBadge.textContent = 'v' + payload.version;
          }
        });
      };

      if (document.readyState === 'complete') {
        doRegister();
      } else {
        window.addEventListener('load', doRegister);
      }
    }

    static initNetworkStatus() {
      const updateOnlineStatus = () => {
        const isOnline = navigator.onLine;
        if (this.offlineBanner) {
          this.offlineBanner.classList.toggle('visible', !isOnline);
        }
        if (!isOnline && this.appBarConnPill) {
          this.updateConnectionStatus('offline');
        }
      };

      window.addEventListener('online', updateOnlineStatus);
      window.addEventListener('offline', updateOnlineStatus);
      updateOnlineStatus();
    }

    static initInstallPrompt() {
      if (globalCapturedPrompt) {
        this.deferredInstallPrompt = globalCapturedPrompt;
        if (!sessionStorage.getItem('fs_pwa_banner_dismissed') && this.installBanner) {
          this.installBanner.classList.add('visible');
        }
      }
      window.addEventListener('beforeinstallprompt', (e) => {
        e.preventDefault();
        this.deferredInstallPrompt = e;
        // Show install banner if user hasn't dismissed it in this session
        if (!sessionStorage.getItem('fs_pwa_banner_dismissed')) {
          this.installBanner?.classList.add('visible');
        }
      });

      this.bannerInstallBtn?.addEventListener('click', () => {
        this.triggerInstall();
      });

      this.bannerDismissBtn?.addEventListener('click', () => {
        this.installBanner?.classList.remove('visible');
        sessionStorage.setItem('fs_pwa_banner_dismissed', 'true');
      });

      window.addEventListener('appinstalled', () => {
        this.deferredInstallPrompt = null;
        this.installBanner?.classList.remove('visible');
        console.log('[FaceStone PWA] App successfully installed.');
      });
    }

    static async triggerInstall() {
      if (this.deferredInstallPrompt) {
        this.deferredInstallPrompt.prompt();
        const choice = await this.deferredInstallPrompt.userChoice;
        if (choice.outcome === 'accepted') {
          console.log('[FaceStone PWA] User accepted installation.');
        }
        this.deferredInstallPrompt = null;
        this.installBanner?.classList.remove('visible');
      } else {
        // Guide for iOS Safari or browsers where prompt cannot be triggered programmatically
        const isIos = /iphone|ipad|ipod/.test(navigator.userAgent.toLowerCase());
        if (isIos) {
          alert('لتثبيت تطبيق فيس ستون على الآيفون:\n١. اضغط على زر المشاركة (Share) أسفل المتصفح.\n٢. اختر "إضافة إلى الصفحة الرئيسية" (Add to Home Screen).');
        } else {
          alert('لتثبيت تطبيق فيس ستون:\nانقر على قائمة المتصفح (⋮) ثم اختر "تثبيت التطبيق" أو "إضافة إلى الشاشة الرئيسية".');
        }
      }
    }

    static initCameraCapture() {
      this.cameraBtn?.addEventListener('click', (e) => {
        e.stopPropagation();
        this.cameraInput?.click();
      });

      this.cameraInput?.addEventListener('change', () => {
        if (this.cameraInput.files && this.cameraInput.files.length > 0) {
          const file = this.cameraInput.files[0];
          if (window.ChatApp) {
            window.ChatApp.selectedFile = file;
            if (window.ChatApp.fileNamePreview) {
              window.ChatApp.fileNamePreview.textContent = '📷 ' + file.name;
            }
            window.ChatApp.filePreviewStrip?.classList.add('active');
          }
        }
      });
    }

    static syncActiveViewFromLocation() {
      const path = window.location.pathname.toLowerCase();
      let view = 'departments';

      if (path.includes('/finance/chat')) {
        view = 'chat';
      } else if (path.includes('/transportation')) {
        view = 'transportation';
      } else if (path.includes('/storage')) {
        view = 'storage';
      } else if (path.includes('/management')) {
        view = 'management';
      } else if (path.includes('/finance')) {
        view = 'finance';
      }

      this.setActiveNav(view);
    }

    static setActiveNav(view) {
      this.activeView = view;
      const tabs = [this.navDepts, this.navChat, this.navTrans, this.navStorage, this.navFinance, this.navMgmt];
      tabs.forEach(tab => tab?.classList.remove('active'));

      let subtitle = 'لوحة التحكم';

      switch (view) {
        case 'chat':
          this.navChat?.classList.add('active');
          subtitle = 'المحادثات الفورية';
          break;
        case 'transportation':
          this.navTrans?.classList.add('active');
          subtitle = 'قسم النقل واللوجستيات';
          break;
        case 'storage':
          this.navStorage?.classList.add('active');
          subtitle = 'قسم المستودعات والتخزين';
          break;
        case 'finance':
          this.navFinance?.classList.add('active');
          subtitle = 'قسم المالية';
          break;
        case 'management':
          this.navMgmt?.classList.add('active');
          subtitle = 'إدارة المصنع';
          break;
        case 'departments':
        default:
          this.navDepts?.classList.add('active');
          subtitle = 'لوحة التحكم والأقسام';
          break;
      }

      if (this.appBarSubtitle) {
        this.appBarSubtitle.textContent = subtitle;
      }
      document.body.classList.toggle('chat-view-active', view === 'chat');
    }

    static syncUserBadge(userParam) {
      const user = userParam || (window.ChatApi ? window.ChatApi.getCurrentUser() : null);
      if (!user) return;

      const initials = (user.fullName || user.username || 'FS')
        .split(' ')
        .map(w => w[0])
        .slice(0, 2)
        .join('')
        .toUpperCase();

      if (this.appBarAvatarBtn) this.appBarAvatarBtn.textContent = initials;
      if (this.sheetAvatar) this.sheetAvatar.textContent = initials;
      if (this.sheetUserName) this.sheetUserName.textContent = user.fullName || user.username;
      if (this.sheetUserRole) this.sheetUserRole.textContent = user.role || 'عضو فيس ستون';

      // Update Department Tabs Visibility based on Role Permissions
      const role = (user.role || '').toUpperCase();
      const isCeo = role === 'CEO';
      const isIt = role === 'IT';
      const isAccountant = role.includes('ACCOUNT');
      const isTransManager = role.includes('TRANSPORT');
      const isStorageManager = role.includes('STORAGE');
      const isFactoryManager = role.includes('FACTORY') || role.includes('MANAGEMENT');

      const hasFinance = (isCeo || isIt || isAccountant);
      const hasTrans = (isCeo || isIt || isTransManager);
      const hasStorage = (isCeo || isIt || isStorageManager);
      const hasMgmt = (isCeo || isIt || isFactoryManager);

      if (this.navFinance) this.navFinance.style.display = hasFinance ? 'flex' : 'none';
      if (this.navTrans) this.navTrans.style.display = hasTrans ? 'flex' : 'none';
      if (this.navStorage) this.navStorage.style.display = hasStorage ? 'flex' : 'none';
      if (this.navMgmt) this.navMgmt.style.display = hasMgmt ? 'flex' : 'none';
    }

    static updateConnectionStatus(status) {
      if (!this.appBarConnPill) return;

      const dot = this.appBarConnPill.querySelector('.fs-appbar-conn-dot');
      const text = this.appBarConnText;

      if (status === 'connected') {
        this.appBarConnPill.style.background = 'rgba(16, 185, 129, 0.12)';
        this.appBarConnPill.style.borderColor = 'rgba(16, 185, 129, 0.3)';
        this.appBarConnPill.style.color = '#10B981';
        if (dot) {
          dot.style.background = '#10B981';
          dot.style.boxShadow = '0 0 6px #10B981';
        }
        if (text) text.textContent = 'متصل';
      } else if (status === 'connecting' || status === 'reconnecting') {
        this.appBarConnPill.style.background = 'rgba(245, 158, 11, 0.12)';
        this.appBarConnPill.style.borderColor = 'rgba(245, 158, 11, 0.3)';
        this.appBarConnPill.style.color = '#F59E0B';
        if (dot) {
          dot.style.background = '#F59E0B';
          dot.style.boxShadow = '0 0 6px #F59E0B';
        }
        if (text) text.textContent = 'جاري الاتصال...';
      } else {
        this.appBarConnPill.style.background = 'rgba(239, 68, 68, 0.12)';
        this.appBarConnPill.style.borderColor = 'rgba(239, 68, 68, 0.3)';
        this.appBarConnPill.style.color = '#EF4444';
        if (dot) {
          dot.style.background = '#EF4444';
          dot.style.boxShadow = '0 0 6px #EF4444';
        }
        if (text) text.textContent = 'غير متصل';
      }
    }

    static openProfileSheet() {
      this.syncUserBadge();
      this.profileBackdrop?.classList.add('open');
    }

    static closeProfileSheet() {
      this.profileBackdrop?.classList.remove('open');
    }

    // =========================================================================
    // GLOBAL APPLICATION UPDATE & PWA CACHE MANAGEMENT
    // =========================================================================

    static setRefreshStatus(message, tone = 'info') {
      if (!this.refreshStatusEl) return;
      this.refreshStatusEl.className = 'dept-refresh-status is-' + tone;
      this.refreshStatusEl.textContent = message;
      this.refreshStatusEl.style.display = message ? 'block' : 'none';
    }

    static setRefreshButtonBusy(isBusy) {
      if (!this.refreshBtn) return;
      this.refreshBtn.disabled = Boolean(isBusy);
      this.refreshBtn.classList.toggle('is-loading', Boolean(isBusy));
    }

    static async fetchServerVersionInfo() {
      const response = await fetch(`/api/app/version?t=${Date.now()}`, {
        method: 'GET',
        cache: 'no-store',
        headers: {
          'Cache-Control': 'no-cache, no-store, must-revalidate',
          'Pragma': 'no-cache'
        }
      });
      if (!response.ok) {
        throw new Error(`HTTP ${response.status}`);
      }
      const json = await response.json();
      if (!json || !json.data) {
        throw new Error('Invalid version response');
      }
      return json.data;
    }

    static async initAppUpdateSupport() {
      // Show post-reload confirmation if user just updated the app
      const justUpdated = sessionStorage.getItem('fs_sw_just_updated');
      if (justUpdated) {
        sessionStorage.removeItem('fs_sw_just_updated');
        sessionStorage.removeItem('fs_expect_sw_reload');
        const updatedVer = localStorage.getItem('fs_known_app_version');
        if (updatedVer && this.versionBadge) {
          this.versionBadge.textContent = 'v' + updatedVer;
        }
        this.setRefreshStatus('تم تحديث الموقع بنجاح', 'success');
      }

      // Listen to BroadcastChannel for open PWA tabs notifications
      try {
        if (typeof BroadcastChannel !== 'undefined') {
          this.updateBroadcast = new BroadcastChannel('facestone_pwa_updates');
          this.updateBroadcast.onmessage = (event) => {
            const msg = event.data || {};
            if (msg.type === 'APP_UPDATE_TRIGGERED') {
              this.setRefreshStatus('يوجد تحديث جديد، جاري التحديث...', 'warning');
              this.safeReloadOnce(msg.version, msg.buildId);
            } else if (msg.type === 'UPDATE_AVAILABLE' && !this.isCheckingUpdate) {
              this.setRefreshStatus('يوجد تحديث جديد، جاري التحديث...', 'warning');
            }
          };
        }
      } catch (e) {
        // BroadcastChannel optional
      }

      // Silently record current deployment version/build on startup
      try {
        const info = await this.fetchServerVersionInfo();
        if (info.version && this.versionBadge) {
          this.versionBadge.textContent = 'v' + info.version;
        }
        if (info.version && !localStorage.getItem('fs_known_app_version')) {
          localStorage.setItem('fs_known_app_version', info.version);
        }
        if (info.buildId && !localStorage.getItem('fs_known_app_build')) {
          localStorage.setItem('fs_known_app_build', info.buildId);
        }
      } catch (e) {
        const fallbackVer = localStorage.getItem('fs_known_app_version');
        if (fallbackVer && this.versionBadge) {
          this.versionBadge.textContent = 'v' + fallbackVer;
        }
      }
    }

    static safeReloadOnce(nextVersion = null, nextBuildId = null) {
      if (this.isReloading) return;

      // Infinite-reload protection: block rapid repeated reloads (< 2.5s) or > 2 reloads in 20s
      const now = Date.now();
      const lastReloadTs = Number(sessionStorage.getItem('fs_last_sw_reload_ts') || '0');
      let recentReloads = [];
      try {
        recentReloads = JSON.parse(sessionStorage.getItem('fs_sw_reload_history') || '[]')
          .filter((ts) => typeof ts === 'number' && (now - ts) < 20000);
      } catch (e) {
        recentReloads = [];
      }

      if ((lastReloadTs && (now - lastReloadTs < 2500)) || recentReloads.length >= 2) {
        console.warn('[FaceStone PWA] Reload cooldown active; preventing reload loop.');
        return;
      }

      recentReloads.push(now);
      this.isReloading = true;
      sessionStorage.setItem('fs_last_sw_reload_ts', String(now));
      sessionStorage.setItem('fs_sw_reload_history', JSON.stringify(recentReloads));
      sessionStorage.setItem('fs_sw_just_updated', '1');
      sessionStorage.removeItem('fs_expect_sw_reload');

      if (nextVersion) {
        localStorage.setItem('fs_known_app_version', nextVersion);
      }
      if (nextBuildId) {
        localStorage.setItem('fs_known_app_build', nextBuildId);
      }

      window.location.reload();
    }

    static async refreshCoreAppCaches(targetCacheName) {
      const cacheName = targetCacheName || ('facestone-pwa-v' + (localStorage.getItem('fs_known_app_version') || '2026.12.17.1'));
      const activeSw = this.swRegistration?.active || navigator.serviceWorker?.controller;

      if (activeSw) {
        await new Promise((resolve) => {
          const timer = setTimeout(resolve, 1800);
          const handler = (ev) => {
            if (ev?.data?.type === 'CACHES_REFRESHED') {
              clearTimeout(timer);
              navigator.serviceWorker?.removeEventListener('message', handler);
              resolve();
            }
          };
          navigator.serviceWorker?.addEventListener('message', handler);
          try {
            activeSw.postMessage({ type: 'REFRESH_CACHES', cacheName });
          } catch (e) {
            clearTimeout(timer);
            navigator.serviceWorker?.removeEventListener('message', handler);
            resolve();
          }
        });
      } else if ('caches' in window) {
        const coreUrls = ['/', '/index.html', '/css/chat-app.css', '/css/mobile-app.css', '/css/storage.css', '/js/storage.js', '/js/mobile-app.js'];
        const cache = await caches.open(cacheName);
        await Promise.allSettled(
          coreUrls.map(async (u) => {
            const r = await fetch(new Request(u, { cache: 'reload' }));
            if (r && r.ok) await cache.put(u, r);
          })
        );
      }
    }

    static async checkForAppUpdates(isManual = true) {
      if (this.isCheckingUpdate || this.isReloading) return;

      this.isCheckingUpdate = true;
      this.setRefreshButtonBusy(true);
      this.setRefreshStatus('جاري البحث عن تحديثات...', 'info');

      try {
        if (!navigator.onLine) {
          throw new Error('Offline');
        }

        const serverInfo = await this.fetchServerVersionInfo();
        const serverVersion = serverInfo.version || '2026.12.17.1';
        const serverBuildId = serverInfo.buildId || serverVersion;

        if (this.versionBadge && serverVersion) {
          this.versionBadge.textContent = 'v' + serverVersion;
        }

        let reg = this.swRegistration;
        if ('serviceWorker' in navigator) {
          if (!reg) {
            reg = await navigator.serviceWorker.getRegistration();
            this.swRegistration = reg || null;
          }
          if (reg) {
            await reg.update();
            // Wait briefly if a new SW entered installing state
            if (reg.installing) {
              await new Promise((resolve) => {
                const inst = reg.installing;
                const timeout = setTimeout(resolve, 2500);
                inst.addEventListener('statechange', () => {
                  if (inst.state === 'installed' || inst.state === 'activated' || inst.state === 'redundant') {
                    clearTimeout(timeout);
                    resolve();
                  }
                });
              });
            }
          }
        }

        const knownBuild = localStorage.getItem('fs_known_app_build');
        const knownVersion = localStorage.getItem('fs_known_app_version');
        const hasWaitingSw = Boolean(reg && reg.waiting);
        const hasBuildDiff = Boolean(knownBuild && serverBuildId && knownBuild !== serverBuildId);
        const hasVersionDiff = Boolean(knownVersion && serverVersion && knownVersion !== serverVersion);

        let missingTargetCache = false;
        if ('caches' in window && serverInfo.cacheName) {
          try {
            const keys = await caches.keys();
            const pwaKeys = keys.filter((k) => k.startsWith('facestone-pwa-'));
            if (pwaKeys.length > 0 && !pwaKeys.includes(serverInfo.cacheName)) {
              missingTargetCache = true;
            }
          } catch (e) {
            // Cache key check optional
          }
        }

        if (hasWaitingSw || hasBuildDiff || hasVersionDiff || missingTargetCache) {
          this.setRefreshStatus('يوجد تحديث جديد، جاري التحديث...', 'warning');

          this.pendingUserUpdateReload = true;
          sessionStorage.setItem('fs_expect_sw_reload', '1');

          try {
            if (this.updateBroadcast) {
              this.updateBroadcast.postMessage({
                type: 'APP_UPDATE_TRIGGERED',
                version: serverVersion,
                buildId: serverBuildId
              });
            }
          } catch (e) {
            // Ignore broadcast error
          }

          if (reg && reg.waiting) {
            await new Promise((resolve) => {
              const timer = setTimeout(resolve, 2000);
              const onCtrl = () => {
                clearTimeout(timer);
                navigator.serviceWorker?.removeEventListener('controllerchange', onCtrl);
                resolve();
              };
              navigator.serviceWorker?.addEventListener('controllerchange', onCtrl);
              reg.waiting.postMessage({ type: 'SKIP_WAITING' });
            });
          }

          await this.refreshCoreAppCaches(serverInfo.cacheName);

          // Pause briefly so the updating status banner is observable before clean reload
          await new Promise((r) => setTimeout(r, 350));
          this.safeReloadOnce(serverVersion, serverBuildId);
          return;
        }

        // Already on the latest version — persist latest signature & ensure offline shell is fresh
        localStorage.setItem('fs_known_app_version', serverVersion);
        localStorage.setItem('fs_known_app_build', serverBuildId);
        await this.refreshCoreAppCaches(serverInfo.cacheName);

        if (isManual) {
          this.setRefreshStatus('الموقع محدث بالفعل', 'success');
        }
      } catch (err) {
        console.warn('[FaceStone PWA] Update check failed:', err);
        this.setRefreshStatus('فشل التحديث، يرجى المحاولة مرة أخرى', 'error');
      } finally {
        this.isCheckingUpdate = false;
        if (!this.isReloading) {
          this.setRefreshButtonBusy(false);
        }
      }
    }
  }

  const bootstrapMobileApp = () => {
    FaceStoneMobileApp.init();
    window.FaceStoneMobileApp = FaceStoneMobileApp;
  };

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', bootstrapMobileApp);
  } else {
    bootstrapMobileApp();
  }

})();
