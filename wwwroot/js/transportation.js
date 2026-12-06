/**
 * FaceStone Transportation Department Management - 4-Section Ordered Workflow
 * Strictly adheres to FaceStone business requirements:
 * 1. الميزان (Internal & External Weighbridge, Departure/Arrival times entered ONLY here, Shipping Time calculation box, mandatory Attachment)
 * 2. يومية التوريد (Sequential Transaction Number per PO, Shipment Date, read-only weights from Section 1, Driver Phone, read-only Departure & Arrival times, Source, PO, mandatory Attachment)
 * 3. بوليصة الشحن (Company, Destination, Shipping Date, Quantity = Net Weight, Material Type powder/slurry, Supervisors, Plate, Driver, Recipient Name & Title, Delivery Status Checklist, Receiving Date, read-only Shipping Time, mandatory Attachment)
 * 4. اكرامية / ملاحظات (Decimal Ikramiya, Notes, Submit & Clear)
 * 
 * NOTE: Total Quantity and Remaining Quantity are NEVER displayed on this page.
 */
(function () {
  'use strict';

  // FaceStone Logistics: Approved Drivers to Shipping Responsible Mapping
  const DRIVER_SHIPPING_RESPONSIBLE_MAP = {
    'ياسر موسى': 'محمد جبيلي',
    'عمرو عصمت': 'عمرو',
    'خالد الميزان': 'محمود زياد',
    'أحمد رفعت': 'م/ علاء',
    'محمد السيد': 'أحمد مصطفى',
    'رضا': 'أحمد مصطفى',
    'مخلص': 'مخلص'
  };

  class TransportationManager {
    constructor() {
      this.isSubmitting = false;
      this.config = null;
      this.currentPo = null;

      // Section file attachments
      this.wbAttachmentFile = null;
      this.dsAttachmentFile = null;
      this.bolAttachmentFile = null;

      // Edit / Resubmit State
      this.editingTxId = null;
      this.editingTx = null;

      this.init();
    }

    init() {
      if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', () => this.bindElements());
      } else {
        this.bindElements();
      }
    }

    bindElements() {
      this.pageRoot = document.getElementById('transportation-page-root');
      if (!this.pageRoot) return;

      // Steps
      this.stepPoEntry = document.getElementById('trans-step-po-entry');
      this.stepForm = document.getElementById('trans-step-form');
      this.stepSuccess = document.getElementById('trans-step-success');

      // User pill & Nav
      this.btnBackToDepts = document.getElementById('trans-back-to-departments-btn');
      this.userNameEl = document.getElementById('trans-user-name');
      this.userRoleEl = document.getElementById('trans-user-role');
      this.userAvatarEl = document.getElementById('trans-user-avatar');

      // Step 1: Warehouse Export Selection (The ONLY source option)
      this.transportSourceMode = 'EXPORT';
      this.exportSearchFilter = document.getElementById('trans-export-search-filter');
      this.exportInputWrap = document.getElementById('trans-export-input-wrap');
      this.exportSelect = document.getElementById('trans-export-select');
      this.exportDetailsCard = document.getElementById('trans-export-details-card');
      this.cardExpNum = document.getElementById('trans-card-exp-num');
      this.cardExpType = document.getElementById('trans-card-exp-type');
      this.cardExpTypeBadge = document.getElementById('trans-card-exp-type-badge');
      this.cardMaterial = document.getElementById('trans-card-material');
      this.cardClient = document.getElementById('trans-card-client');
      this.cardDest = document.getElementById('trans-card-dest');
      this.cardLocation = document.getElementById('trans-card-location');
      this.cardTotalQty = document.getElementById('trans-card-total-qty');
      this.cardRef = document.getElementById('trans-card-ref');
      this.cardBatch = document.getElementById('trans-card-batch');
      this.cardPoInfo = document.getElementById('trans-card-po-info');
      this.cardDate = document.getElementById('trans-card-date');
      this.eligibleExports = [];
      this.selectedExport = null;
      this.currentExport = null;
      this.destQtyUserEdited = false;
      this.hasLockedInternalWb = false;

      this.poLookupForm = document.getElementById('trans-po-lookup-form');
      this.poContinueBtn = document.getElementById('trans-po-continue-btn');
      this.poSpinner = document.getElementById('trans-po-spinner');
      this.poContinueText = document.getElementById('trans-po-continue-text');
      this.poErrorAlert = document.getElementById('trans-po-error-alert');
      this.poErrorTitle = document.getElementById('trans-po-error-title');
      this.poErrorDesc = document.getElementById('trans-po-error-desc');
      this.poErrorClose = document.getElementById('trans-po-error-close');

      // Step 2: Section A — Warehouse Export Information
      this.btnChangePo = document.getElementById('trans-btn-change-po');
      this.summaryPo = document.getElementById('trans-summary-po');
      this.summaryExportType = document.getElementById('trans-summary-export-type');
      this.summaryMaterial = document.getElementById('trans-summary-material');
      this.summaryRefBatch = document.getElementById('trans-summary-ref-batch');
      this.summaryTotalQty = document.getElementById('trans-summary-total-qty');
      this.summaryUnit = document.getElementById('trans-summary-unit');
      this.summarySupplier = document.getElementById('trans-summary-supplier');
      this.summaryDestination = document.getElementById('trans-summary-destination');
      this.summarySource = document.getElementById('trans-summary-source');
      this.exportItemsSection = document.getElementById('trans-export-items-section');
      this.exportItemsTbody = document.getElementById('trans-export-items-tbody');

      // Project Code (Optional)
      this.projectCodeSelect = document.getElementById('trans-project-code-select');

      // Form Container & Alert
      this.form = document.getElementById('trans-entry-form');
      this.alertBanner = document.getElementById('trans-form-alert');
      this.alertIcon = document.getElementById('trans-alert-icon');
      this.alertTitle = document.getElementById('trans-alert-title');
      this.alertDesc = document.getElementById('trans-alert-desc');
      this.alertCloseBtn = document.getElementById('trans-alert-close');

      // ==============================================================
      // B. Internal Weighbridge & C. Destination Weighbridge
      // ==============================================================
      this.wbInternalCodeInput = document.getElementById('trans-wb-internal-code');
      this.wbIntCodeLock = document.getElementById('trans-wb-int-code-lock');
      this.wbIntLoaded = document.getElementById('trans-wb-int-loaded');
      this.wbIntEmpty = document.getElementById('trans-wb-int-empty');
      this.wbIntNet = document.getElementById('trans-wb-int-net');
      this.wbIntLoadedTime = document.getElementById('trans-wb-int-loaded-time');
      this.wbIntTimeLock = document.getElementById('trans-wb-int-time-lock');

      // C. Destination Weighbridge (Single Quantity Input ONLY)
      this.wbDestQuantity = document.getElementById('trans-wb-dest-quantity');
      this.wbDestUnit = document.getElementById('trans-wb-dest-unit');

      // Shipment Date, Departure (from Internal WB), Manual Arrival & Auto Shipping Duration
      this.txDateInput = document.getElementById('trans-date-input');
      this.departureDisplay = document.getElementById('trans-departure-display');
      this.arrivalInput = document.getElementById('trans-arrival-input');
      this.arrivalError = document.getElementById('trans-arrival-error');

      // Shipping Duration Box
      this.shippingTimeDisplay = document.getElementById('trans-shipping-time-display');
      this.shippingTimeError = document.getElementById('trans-shipping-time-error');

      // Section B/C Attachment: Weighbridge
      this.wbAttachmentInput = document.getElementById('trans-wb-attachment-input');
      this.wbDropzone = document.getElementById('trans-wb-dropzone');
      this.wbPlaceholder = document.getElementById('trans-wb-placeholder');
      this.wbFilePreview = document.getElementById('trans-wb-file-preview');
      this.wbFileName = document.getElementById('trans-wb-file-name');
      this.wbFileSize = document.getElementById('trans-wb-file-size');
      this.wbRemoveBtn = document.getElementById('trans-wb-remove-btn');
      this.wbAttachmentError = document.getElementById('trans-wb-attachment-error');

      // ==============================================================
      // D1. Daily Supply & Weights Summary
      // ==============================================================
      this.txNumberInput = document.getElementById('trans-number-input');
      this.internalNetDisplay = document.getElementById('trans-internal-net-display');
      this.externalNetDisplay = document.getElementById('trans-external-net-display');
      this.netWeightDisplay = document.getElementById('trans-net-weight-display');
      this.netWeightUnit = document.getElementById('trans-net-weight-unit');
      this.wasteDisplay = document.getElementById('trans-waste-display');
      this.driverPhoneInput = document.getElementById('trans-driver-phone-input');
      this.sourceDisplay = document.getElementById('trans-source-display');
      this.dailyPoDisplay = document.getElementById('trans-daily-po-display');

      // Daily Supply Attachment
      this.dsAttachmentInput = document.getElementById('trans-ds-attachment-input');
      this.dsDropzone = document.getElementById('trans-ds-dropzone');
      this.dsPlaceholder = document.getElementById('trans-ds-placeholder');
      this.dsFilePreview = document.getElementById('trans-ds-file-preview');
      this.dsFileName = document.getElementById('trans-ds-file-name');
      this.dsFileSize = document.getElementById('trans-ds-file-size');
      this.dsRemoveBtn = document.getElementById('trans-ds-remove-btn');
      this.dsAttachmentError = document.getElementById('trans-ds-attachment-error');

      // ==============================================================
      // D2. Transportation Information & Bill of Lading
      // ==============================================================
      this.companyInput = document.getElementById('trans-company-input');
      this.destinationInput = document.getElementById('trans-destination-input');
      this.shipDateDisplay = document.getElementById('trans-ship-date-display');
      this.quantityDisplay = document.getElementById('trans-quantity-display');
      this.quantityUnitDisplay = document.getElementById('trans-quantity-unit-display');
      this.materialSelect = document.getElementById('trans-material-select');
      this.shipSupSelect = document.getElementById('trans-ship-sup-select');
      this.deptSupSelect = document.getElementById('trans-dept-sup-select');
      this.carInput = document.getElementById('trans-car-input');
      this.driverSelect = document.getElementById('trans-driver-select');
      this.driverCombo = document.getElementById('trans-driver-combo');
      this.driverComboTrigger = document.getElementById('trans-driver-combo-trigger');
      this.driverComboLabel = document.getElementById('trans-driver-combo-label');
      this.driverComboPanel = document.getElementById('trans-driver-combo-panel');
      this.driverComboSearch = document.getElementById('trans-driver-combo-search');
      this.driverComboList = document.getElementById('trans-driver-combo-list');
      this.recNameInput = document.getElementById('trans-rec-name-input');
      this.recTitleSelect = document.getElementById('trans-rec-title-select');
      this.shippingRespInput = document.getElementById('trans-shipping-responsible-input');
      this.statusSafeCheckbox = document.getElementById('trans-status-safe');
      this.statusIntactCheckbox = document.getElementById('trans-status-intact');
      this.recStatusError = document.getElementById('trans-rec-status-error');
      this.recDateInput = document.getElementById('trans-rec-date-input');
      this.bolShippingTimeDisplay = document.getElementById('trans-bol-shipping-time-display');

      // Section 3 Attachment: Bill of Lading
      this.bolAttachmentInput = document.getElementById('trans-bol-attachment-input');
      this.bolDropzone = document.getElementById('trans-bol-dropzone');
      this.bolPlaceholder = document.getElementById('trans-bol-placeholder');
      this.bolFilePreview = document.getElementById('trans-bol-file-preview');
      this.bolFileName = document.getElementById('trans-bol-file-name');
      this.bolFileSize = document.getElementById('trans-bol-file-size');
      this.bolRemoveBtn = document.getElementById('trans-bol-remove-btn');
      this.bolAttachmentError = document.getElementById('trans-bol-attachment-error');

      // ==============================================================
      // 4. SECTION 4: اكرامية / ملاحظات
      // ==============================================================
      this.custodyInput = document.getElementById('trans-custody-input');
      this.ikramiyaInput = document.getElementById('trans-ikramiya-input');
      this.notesInput = document.getElementById('trans-notes-input');

      // Actions
      this.submitBtn = document.getElementById('trans-submit-btn');
      this.submitIcon = document.getElementById('trans-submit-icon');
      this.submitSpinner = document.getElementById('trans-submit-spinner');
      this.submitBtnText = document.getElementById('trans-submit-btn-text');
      this.clearBtn = document.getElementById('trans-clear-btn');
      this.refreshBtn = document.getElementById('trans-refresh-btn');

      // Confirmation Modal
      this.confirmModal = document.getElementById('trans-confirm-modal');
      this.confirmCancelBtn = document.getElementById('trans-confirm-cancel-btn');
      this.confirmProceedBtn = document.getElementById('trans-confirm-proceed-btn');

      // Success Step Elements
      this.successTxNumber = document.getElementById('trans-success-tx-number');
      this.successPoNumber = document.getElementById('trans-success-po-number');
      this.successCompany = document.getElementById('trans-success-company');
      this.successDestination = document.getElementById('trans-success-destination');
      this.successMaterial = document.getElementById('trans-success-material');
      this.successIntWeight = document.getElementById('trans-success-int-weight');
      this.successExtWeight = document.getElementById('trans-success-ext-weight');
      this.successNetWeight = document.getElementById('trans-success-net-weight');
      this.successWaste = document.getElementById('trans-success-waste');
      this.successShippingTime = document.getElementById('trans-success-shipping-time');
      this.btnNewPo = document.getElementById('trans-btn-new-po');
      this.btnViewRecentFromSuccess = document.getElementById('trans-btn-view-recent-from-success');

      // Recent Transactions Table & Filter Controls
      this.recentTableBody = document.getElementById('trans-recent-tbody');
      this.tableSearchInput = document.getElementById('trans-table-search-input');
      this.filterExportType = document.getElementById('trans-filter-export-type');
      this.filterProjectCode = document.getElementById('trans-filter-project-code');
      this.filterStatus = document.getElementById('trans-filter-status');
      this.allRecentRecords = [];

      this.bindEvents();
      this.setupAttachmentHandlers();
      this.loadConfig();
      this.loadEligibleExports();
    }

    bindEvents() {
      // Step 1: Export Search & Selection (Warehouse Export is the ONLY source)
      this.exportSearchFilter?.addEventListener('input', () => {
        this.filterExportOptions();
      });

      this.exportSelect?.addEventListener('change', () => {
        this.onExportSelected(this.exportSelect.value);
      });

      // Step 1: Form Submit (Continue to Step 2)
      this.poLookupForm?.addEventListener('submit', (e) => {
        e.preventDefault();
        this.handlePoLookup();
      });

      this.poErrorClose?.addEventListener('click', () => {
        if (this.poErrorAlert) this.poErrorAlert.style.display = 'none';
      });

      // Filter bar listeners for recent table
      this.tableSearchInput?.addEventListener('input', () => this.applyTableFilters());
      this.filterExportType?.addEventListener('change', () => this.applyTableFilters());
      this.filterProjectCode?.addEventListener('change', () => this.applyTableFilters());
      this.filterStatus?.addEventListener('change', () => this.applyTableFilters());

      // Change PO button
      this.btnChangePo?.addEventListener('click', () => {
        this.showPoEntryStep();
      });

      // Navigation back to departments
      this.btnBackToDepts?.addEventListener('click', () => {
        if (window.ChatApp?.showView) {
          window.ChatApp.showView('departments');
        }
      });

      // Searchable Driver Combo Events
      this.driverComboTrigger?.addEventListener('click', (e) => {
        e.stopPropagation();
        this.toggleDriverCombo();
      });

      this.driverComboSearch?.addEventListener('click', (e) => {
        e.stopPropagation();
      });

      this.driverComboSearch?.addEventListener('input', (e) => {
        this.renderDriverComboList(e.target.value);
      });

      document.addEventListener('click', (e) => {
        if (this.driverCombo && !this.driverCombo.contains(e.target)) {
          this.toggleDriverCombo(false);
        }
      });

      this.driverSelect?.addEventListener('change', () => {
        this.syncDriverComboFromSelect();
      });

      // Internal Weighbridge weight inputs (used only if export lacked internal WB weights)
      [this.wbIntLoaded, this.wbIntEmpty].forEach(input => {
        input?.addEventListener('input', () => this.recalculateAllWeights());
      });

      // Destination Weighbridge Quantity input (Single Input — defaulted from Internal Net Weight)
      this.wbDestQuantity?.addEventListener('input', () => {
        this.destQtyUserEdited = true;
        this.recalculateAllWeights();
      });

      // Shipment Date display sync
      this.txDateInput?.addEventListener('input', () => {
        const val = this.formatDateTimeDisplay(this.txDateInput.value);
        if (this.shipDateDisplay) this.shipDateDisplay.value = val;
      });

      // Internal Weighbridge Loaded Departure Time -> sync Departure display & Shipping Duration
      const onIntLoadedChange = () => {
        const val = this.formatDateTimeDisplay(this.wbIntLoadedTime?.value);
        if (this.departureDisplay) this.departureDisplay.value = val;
        this.recalculateShippingTime();
      };
      this.wbIntLoadedTime?.addEventListener('input', onIntLoadedChange);
      this.wbIntLoadedTime?.addEventListener('change', onIntLoadedChange);

      // Manual Arrival Time input -> recalculate Shipping Duration immediately
      const onArrivalChange = () => {
        this.recalculateShippingTime();
      };
      this.arrivalInput?.addEventListener('input', onArrivalChange);
      this.arrivalInput?.addEventListener('change', onArrivalChange);

      // Form Submission
      this.form?.addEventListener('submit', (e) => {
        e.preventDefault();
        this.handleFormSubmit();
      });

      // Form Clear
      this.clearBtn?.addEventListener('click', () => {
        if (this.confirmModal) {
          this.confirmModal.style.display = 'flex';
        } else {
          this.resetFormKeepPo();
        }
      });
      this.confirmCancelBtn?.addEventListener('click', () => {
        if (this.confirmModal) this.confirmModal.style.display = 'none';
      });
      this.confirmProceedBtn?.addEventListener('click', () => {
        if (this.confirmModal) this.confirmModal.style.display = 'none';
        this.resetFormKeepPo();
      });

      // Alert close
      this.alertCloseBtn?.addEventListener('click', () => {
        this.hideAlert();
      });

      // Refresh recent table
      this.refreshBtn?.addEventListener('click', () => {
        this.loadRecentTransactions();
      });

      // Success Actions
      this.btnNewPo?.addEventListener('click', () => {
        this.showPoEntryStep();
      });
      this.btnViewRecentFromSuccess?.addEventListener('click', () => {
        const recentSec = document.getElementById('trans-recent-section');
        if (recentSec) {
          recentSec.scrollIntoView({ behavior: 'smooth' });
        }
      });
    }

    setupAttachmentHandlers() {
      // 1. Weighbridge Attachment
      this.setupSingleAttachment(
        this.wbAttachmentInput,
        this.wbDropzone,
        this.wbPlaceholder,
        this.wbFilePreview,
        this.wbFileName,
        this.wbFileSize,
        this.wbRemoveBtn,
        this.wbAttachmentError,
        (file) => { this.wbAttachmentFile = file; }
      );

      // 2. Daily Supply Attachment
      this.setupSingleAttachment(
        this.dsAttachmentInput,
        this.dsDropzone,
        this.dsPlaceholder,
        this.dsFilePreview,
        this.dsFileName,
        this.dsFileSize,
        this.dsRemoveBtn,
        this.dsAttachmentError,
        (file) => { this.dsAttachmentFile = file; }
      );

      // 3. Bill of Lading Attachment
      this.setupSingleAttachment(
        this.bolAttachmentInput,
        this.bolDropzone,
        this.bolPlaceholder,
        this.bolFilePreview,
        this.bolFileName,
        this.bolFileSize,
        this.bolRemoveBtn,
        this.bolAttachmentError,
        (file) => { this.bolAttachmentFile = file; }
      );
    }

    setupSingleAttachment(inputEl, dropzoneEl, placeholderEl, previewEl, nameEl, sizeEl, removeBtnEl, errorEl, setFileCallback) {
      if (!inputEl) return;

      const allowedExts = ['.pdf', '.jpg', '.jpeg'];
      const maxSizeBytes = 25 * 1024 * 1024; // 25 MB

      const handleSelectedFile = (file) => {
        if (!file) return;

        if (errorEl) {
          errorEl.textContent = '';
          errorEl.style.display = 'none';
        }

        const ext = '.' + file.name.split('.').pop().toLowerCase();
        if (!allowedExts.includes(ext)) {
          if (errorEl) {
            errorEl.textContent = 'نوع الملف غير مدعوم. الملفات المسموحة فقط: PDF, JPG, JPEG.';
            errorEl.style.display = 'block';
          }
          return;
        }

        if (file.size > maxSizeBytes) {
          if (errorEl) {
            errorEl.textContent = 'حجم الملف يتجاوز الحد الأقصى المسموح (25 ميجابايت).';
            errorEl.style.display = 'block';
          }
          return;
        }

        setFileCallback(file);

        if (nameEl) nameEl.textContent = file.name;
        if (sizeEl) sizeEl.textContent = this.formatFileSize(file.size);
        if (placeholderEl) placeholderEl.style.display = 'none';
        if (previewEl) previewEl.style.display = 'flex';
      };

      inputEl.addEventListener('change', () => {
        if (inputEl.files && inputEl.files[0]) {
          handleSelectedFile(inputEl.files[0]);
        }
      });

      removeBtnEl?.addEventListener('click', (e) => {
        e.stopPropagation();
        inputEl.value = '';
        setFileCallback(null);
        if (placeholderEl) placeholderEl.style.display = 'flex';
        if (previewEl) previewEl.style.display = 'none';
        if (errorEl) {
          errorEl.textContent = '';
          errorEl.style.display = 'none';
        }
      });

      // Drag & Drop
      if (dropzoneEl) {
        ['dragenter', 'dragover'].forEach(eventName => {
          dropzoneEl.addEventListener(eventName, (e) => {
            e.preventDefault();
            e.stopPropagation();
            dropzoneEl.classList.add('dragover');
          });
        });

        ['dragleave', 'drop'].forEach(eventName => {
          dropzoneEl.addEventListener(eventName, (e) => {
            e.preventDefault();
            e.stopPropagation();
            dropzoneEl.classList.remove('dragover');
          });
        });

        dropzoneEl.addEventListener('drop', (e) => {
          if (e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files[0]) {
            inputEl.files = e.dataTransfer.files;
            handleSelectedFile(e.dataTransfer.files[0]);
          }
        });
      }
    }

    formatFileSize(bytes) {
      if (bytes < 1024) return `${bytes} B`;
      if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
      return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
    }

    async loadConfig() {
      try {
        const res = await window.ChatApi?.getTransportationConfig();
        if (res && res.success && res.data) {
          this.config = res.data;
          this.populateDropdowns(res.data);
          this.populateProjectCodes(res.data.projectCodes || []);
        }
      } catch (err) {
        console.error('Failed to load transportation config:', err);
      }
    }

    populateDropdowns(cfg) {
      if (this.driverSelect) {
        const currentVal = this.driverSelect.value;
        this.driverSelect.innerHTML = '<option value="" disabled selected>-- اختر السائق من السجلات المعتمدة --</option>';

        // Predefined drivers from config or built-in fallback
        const predefined = (cfg && Array.isArray(cfg.predefinedDrivers) && cfg.predefinedDrivers.length > 0)
          ? cfg.predefinedDrivers
          : [
            { id: 1, name: "ياسر موسى", nameArabic: "ياسر موسى", shippingResponsible: "محمد جبيلي", displayText: "ياسر موسى (مسؤول الشحن: محمد جبيلي)" },
            { id: 2, name: "عمرو عصمت", nameArabic: "عمرو عصمت", shippingResponsible: "عمرو", displayText: "عمرو عصمت (مسؤول الشحن: عمرو)" },
            { id: 3, name: "خالد الميزان", nameArabic: "خالد الميزان", shippingResponsible: "محمود زياد", displayText: "خالد الميزان (مسؤول الشحن: محمود زياد)" },
            { id: 4, name: "أحمد رفعت", nameArabic: "أحمد رفعت", shippingResponsible: "م/ علاء", displayText: "أحمد رفعت (مسؤول الشحن: م/ علاء)" },
            { id: 5, name: "محمد السيد", nameArabic: "محمد السيد", shippingResponsible: "أحمد مصطفى", displayText: "محمد السيد (مسؤول الشحن: أحمد مصطفى)" },
            { id: 6, name: "رضا", nameArabic: "رضا", shippingResponsible: "أحمد مصطفى", displayText: "رضا (مسؤول الشحن: أحمد مصطفى)" },
            { id: 7, name: "مخلص", nameArabic: "مخلص", shippingResponsible: "مخلص", displayText: "مخلص (مسؤول الشحن: مخلص)" }
          ];

        this.cachedPredefinedDrivers = predefined;
        this.cachedAllDrivers = (cfg && Array.isArray(cfg.drivers)) ? cfg.drivers : predefined.map(d => d.name);

        // 1. Group for Predefined Drivers
        const groupPredefined = document.createElement('optgroup');
        groupPredefined.label = 'السائقين المعتمدين ومسؤولي شركة الشحن';
        predefined.forEach(d => {
          const opt = document.createElement('option');
          opt.value = d.name;
          const shippingResp = d.shippingResponsible || DRIVER_SHIPPING_RESPONSIBLE_MAP[d.name] || '';
          opt.textContent = d.displayText || `${d.name} (مسؤول الشحن: ${shippingResp})`;
          groupPredefined.appendChild(opt);
        });
        this.driverSelect.appendChild(groupPredefined);

        // 2. Group for Historical DB Drivers (not matching any predefined)
        const extraDrivers = this.cachedAllDrivers.filter(d =>
          !predefined.some(p => p.name.toLowerCase() === d.toLowerCase())
        );

        if (extraDrivers.length > 0) {
          const groupExtra = document.createElement('optgroup');
          groupExtra.label = 'سائقين مسجلين مسبقاً في النظام (سجلات تاريخية)';
          extraDrivers.forEach(d => {
            const opt = document.createElement('option');
            opt.value = d;
            opt.textContent = d;
            groupExtra.appendChild(opt);
          });
          this.driverSelect.appendChild(groupExtra);
        }

        if (currentVal) {
          this.driverSelect.value = currentVal;
        }
        this.syncDriverComboFromSelect();
        this.renderDriverComboList('');
      }
    }

    toggleDriverCombo(show) {
      if (!this.driverComboPanel) return;
      const willShow = (typeof show === 'boolean') ? show : (this.driverComboPanel.style.display === 'none');
      if (willShow) {
        this.driverComboPanel.style.display = 'block';
        if (this.driverComboSearch) {
          this.driverComboSearch.value = '';
          this.renderDriverComboList('');
          setTimeout(() => this.driverComboSearch.focus(), 60);
        }
      } else {
        this.driverComboPanel.style.display = 'none';
      }
    }

    selectDriver(driverName, displayText) {
      if (this.driverSelect) {
        // Ensure option exists in select
        if (!Array.from(this.driverSelect.options).some(o => o.value === driverName)) {
          const opt = document.createElement('option');
          opt.value = driverName;
          opt.textContent = displayText || driverName;
          this.driverSelect.appendChild(opt);
        }
        this.driverSelect.value = driverName;
        this.driverSelect.dispatchEvent(new Event('change', { bubbles: true }));
      }

      this.syncDriverComboFromSelect();

      if (this.shippingRespInput) {
        const cleanName = (driverName || '').trim();
        const resp = DRIVER_SHIPPING_RESPONSIBLE_MAP[cleanName] || (this.cachedPredefinedDrivers && this.cachedPredefinedDrivers.find(p => p.name === cleanName)?.shippingResponsible) || '';
        this.shippingRespInput.value = resp;
      }

      if (this.driverComboTrigger) {
        this.driverComboTrigger.classList.remove('error');
      }
      const errEl = document.getElementById('trans-driver-error');
      if (errEl) {
        errEl.textContent = '';
        errEl.style.display = 'none';
      }
      this.toggleDriverCombo(false);
    }

    syncDriverComboFromSelect() {
      if (!this.driverSelect || !this.driverComboLabel) return;
      const selVal = this.driverSelect.value ? this.driverSelect.value.trim() : '';
      if (!selVal) {
        this.driverComboLabel.textContent = '-- اختر السائق من السجلات المعتمدة --';
        this.driverComboLabel.style.color = '#64748B';
        this.driverComboLabel.style.fontWeight = 'normal';
        if (this.shippingRespInput) this.shippingRespInput.value = '';
        return;
      }

      const predefined = this.cachedPredefinedDrivers || [];
      const match = predefined.find(p => p.name.toLowerCase() === selVal.toLowerCase());
      const shippingResp = (match && match.shippingResponsible) || DRIVER_SHIPPING_RESPONSIBLE_MAP[selVal] || '';
      const display = match ? (match.displayText || `${match.name} (مسؤول الشحن: ${shippingResp})`) : (shippingResp ? `${selVal} (مسؤول الشحن: ${shippingResp})` : selVal);

      this.driverComboLabel.textContent = display;
      this.driverComboLabel.style.color = '#0F172A';
      this.driverComboLabel.style.fontWeight = '700';

      if (this.shippingRespInput) {
        this.shippingRespInput.value = shippingResp;
      }
    }

    renderDriverComboList(searchQuery) {
      if (!this.driverComboList) return;
      const q = (searchQuery || '').trim().toLowerCase();

      const predefined = this.cachedPredefinedDrivers || [];
      const allDrivers = this.cachedAllDrivers || [];

      // Filter predefined drivers
      const filteredPredefined = predefined.filter(d => {
        if (!q) return true;
        const resp = d.shippingResponsible || DRIVER_SHIPPING_RESPONSIBLE_MAP[d.name] || '';
        return (d.name || '').toLowerCase().includes(q)
          || (d.nameArabic || '').toLowerCase().includes(q)
          || resp.toLowerCase().includes(q)
          || (d.displayText || '').toLowerCase().includes(q);
      });

      // Filter historical drivers (not in predefined)
      const historical = allDrivers.filter(d =>
        !predefined.some(p => p.name.toLowerCase() === d.toLowerCase())
      ).filter(d => {
        if (!q) return true;
        return d.toLowerCase().includes(q);
      });

      if (filteredPredefined.length === 0 && historical.length === 0) {
        this.driverComboList.innerHTML = '<div style="padding: 12px; text-align: center; color: #64748B; font-size: 0.85rem;">لا يوجد سائق مطابق لنتيجة البحث.</div>';
        return;
      }

      let html = '';

      if (filteredPredefined.length > 0) {
        html += '<div style="padding: 6px 10px; font-size: 0.75rem; font-weight: 800; color: #0284C7; background: #F0F9FF; border-bottom: 1px solid #BAE6FD; border-radius: 4px; margin-bottom: 4px;">السائقين المعتمدين ومسؤولي شركة الشحن</div>';
        filteredPredefined.forEach(d => {
          const isSelected = (this.driverSelect?.value || '').toLowerCase() === d.name.toLowerCase();
          const shippingResp = d.shippingResponsible || DRIVER_SHIPPING_RESPONSIBLE_MAP[d.name] || '';
          const disp = d.displayText || `${d.name} (مسؤول الشحن: ${shippingResp})`;
          html += `
            <button type="button" class="trans-driver-option" data-driver-name="${this.escapeHtml(d.name)}" data-display-text="${this.escapeHtml(disp)}" style="width: 100%; text-align: right; background: ${isSelected ? '#EFF6FF' : 'transparent'}; border: none; border-bottom: 1px solid #F1F5F9; padding: 8px 10px; cursor: pointer; display: flex; justify-content: space-between; align-items: center; border-radius: 6px; transition: background 0.15s ease;">
              <div>
                <span style="font-weight: 700; color: #0F172A; display: inline-block;">${this.escapeHtml(d.name)}</span>
                ${shippingResp ? `<span style="font-weight: 600; color: #1E3A8A; margin-right: 8px; font-size: 0.82rem;">(مسؤول الشحن: ${this.escapeHtml(shippingResp)})</span>` : ''}
              </div>
              <span style="font-size: 0.72rem; font-weight: 700; color: #0369A1; background: #E0F2FE; padding: 2px 8px; border-radius: 12px;">معتمد</span>
            </button>
          `;
        });
      }

      if (historical.length > 0) {
        html += '<div style="padding: 6px 10px; font-size: 0.75rem; font-weight: 800; color: #475569; background: #F8FAFC; border-bottom: 1px solid #E2E8F0; border-radius: 4px; margin: 6px 0 4px 0;">سائقين سابقين مسجلين في النظام</div>';
        historical.forEach(d => {
          const isSelected = (this.driverSelect?.value || '').toLowerCase() === d.toLowerCase();
          html += `
            <button type="button" class="trans-driver-option" data-driver-name="${this.escapeHtml(d)}" data-display-text="${this.escapeHtml(d)}" style="width: 100%; text-align: right; background: ${isSelected ? '#EFF6FF' : 'transparent'}; border: none; border-bottom: 1px solid #F1F5F9; padding: 8px 10px; cursor: pointer; display: flex; justify-content: space-between; align-items: center; border-radius: 6px; transition: background 0.15s ease;">
              <div>
                <span style="font-weight: 700; color: #0F172A;">${this.escapeHtml(d)}</span>
              </div>
              <span style="font-size: 0.72rem; color: #64748B;">سجل سابق</span>
            </button>
          `;
        });
      }

      this.driverComboList.innerHTML = html;

      // Attach click listeners to options
      this.driverComboList.querySelectorAll('.trans-driver-option').forEach(btn => {
        btn.addEventListener('click', (e) => {
          e.stopPropagation();
          const dName = btn.getAttribute('data-driver-name');
          const dText = btn.getAttribute('data-display-text');
          this.selectDriver(dName, dText);
        });
        btn.addEventListener('mouseenter', () => {
          btn.style.background = '#F1F5F9';
        });
        btn.addEventListener('mouseleave', () => {
          const isSel = (this.driverSelect?.value || '').toLowerCase() === (btn.getAttribute('data-driver-name') || '').toLowerCase();
          btn.style.background = isSel ? '#EFF6FF' : 'transparent';
        });
      });
    }

    populateProjectCodes(codes) {
      if (!Array.isArray(codes)) return;

      // 1. Populate form select (Section 2)
      if (this.projectCodeSelect) {
        const currentVal = this.projectCodeSelect.value;
        this.projectCodeSelect.innerHTML = '<option value="">-- غير محدد (بدون كود مشروع - شحنة عامة) --</option>';
        codes.forEach(p => {
          const opt = document.createElement('option');
          opt.value = p.id;
          opt.setAttribute('data-code', p.code);
          const clientPart = p.clientName ? ` (${p.clientName})` : '';
          opt.textContent = `[${p.code}] ${p.projectName}${clientPart}`;
          this.projectCodeSelect.appendChild(opt);
        });
        if (currentVal) this.projectCodeSelect.value = currentVal;
      }

      // 2. Populate filter dropdown in recent records table
      if (this.filterProjectCode) {
        const currentVal = this.filterProjectCode.value;
        this.filterProjectCode.innerHTML = [
          '<option value="all">كل أكواد المشاريع</option>',
          '<option value="none">غير محدد (بدون كود)</option>',
          ...codes.map(p => `<option value="${p.code}">[${p.code}] ${p.projectName}</option>`)
        ].join('');
        if (currentVal) this.filterProjectCode.value = currentVal;
      }
    }

    filterExportOptions() {
      if (!this.exportSelect) return;
      const term = (this.exportSearchFilter?.value || '').trim().toLowerCase();
      const currentSelectedVal = this.exportSelect.value;

      const filtered = !term ? this.eligibleExports : this.eligibleExports.filter(exp => {
        const num = (exp.exportTransactionNumber || `${exp.transactionNumber}`).toLowerCase();
        const client = (exp.clientName || '').toLowerCase();
        const mat = (exp.materialType || exp.materialName || '').toLowerCase();
        const dest = (exp.destinationName || '').toLowerCase();
        const ref = (exp.sampleCode || exp.batchNumber || exp.manufactureNumber || '').toLowerCase();
        return num.includes(term) || client.includes(term) || mat.includes(term) || dest.includes(term) || ref.includes(term);
      });

      if (filtered.length === 0) {
        this.exportSelect.innerHTML = '<option value="">-- لا توجد أذونات صرف مطابقة لبحثك --</option>';
        if (this.exportDetailsCard) this.exportDetailsCard.style.display = 'none';
        this.selectedExport = null;
        return;
      }

      this.exportSelect.innerHTML = [
        '<option value="">-- اختر إذن صرف المستودع المعتمد --</option>',
        ...filtered.map(exp => {
          const typeLabel = exp.exportType === 'FINISHED_PRODUCT' ? 'منتج نهائي' : 'مواد خام';
          const totalQty = Number(exp.totalExportQuantity || exp.originalExportQuantity || 0).toFixed(3);
          const unit = this.escapeHtml(exp.unit || 'كجم');
          const client = this.escapeHtml(exp.clientName || 'عميل');
          const mat = this.escapeHtml(exp.materialType || exp.materialName || (exp.items && exp.items[0]?.materialName) || 'بضاعة');
          return `<option value="${exp.exportTransactionNumber}">${exp.exportTransactionNumber} | [${typeLabel}] ${client} - ${mat} (الكمية: ${totalQty} ${unit})</option>`;
        })
      ].join('');

      if (currentSelectedVal && filtered.some(e => e.exportTransactionNumber === currentSelectedVal)) {
        this.exportSelect.value = currentSelectedVal;
        this.onExportSelected(currentSelectedVal);
      }
    }

    async loadEligibleExports() {
      if (!this.exportSelect) return;
      try {
        const res = await window.ChatApi?.getEligibleTransportationExports();
        if (res && res.success && Array.isArray(res.data)) {
          this.eligibleExports = res.data;
          this.filterExportOptions();
        }
      } catch (err) {
        console.error('Failed to load eligible exports for transportation:', err);
      }
    }

    onExportSelected(txNumber) {
      if (!txNumber) {
        this.selectedExport = null;
        if (this.exportDetailsCard) this.exportDetailsCard.style.display = 'none';
        return;
      }

      const exp = this.eligibleExports.find(e => 
        e.exportTransactionNumber === txNumber || 
        e.transactionNumber == txNumber || 
        `#${e.transactionNumber}` === txNumber
      );
      if (!exp) return;
      this.selectedExport = exp;

      const isFinished = exp.exportType === 'FINISHED_PRODUCT';
      const typeLabel = isFinished ? 'منتج نهائي' : 'مواد خام';
      const matName = exp.materialType || exp.materialName || (exp.items && exp.items[0]?.materialName) || 'بضاعة';
      const total = Number(exp.totalExportQuantity || exp.originalExportQuantity || 0);
      const unit = exp.unit || 'كجم';

      if (this.exportDetailsCard) this.exportDetailsCard.style.display = 'block';
      if (this.cardExpNum) this.cardExpNum.textContent = exp.exportTransactionNumber;
      if (this.cardExpType) this.cardExpType.textContent = typeLabel;
      if (this.cardExpTypeBadge) {
        this.cardExpTypeBadge.textContent = typeLabel;
        this.cardExpTypeBadge.style.background = isFinished ? '#2563EB' : '#059669';
      }
      if (this.cardMaterial) this.cardMaterial.textContent = matName;
      if (this.cardClient) this.cardClient.textContent = exp.clientName || 'عميل';
      if (this.cardDest) this.cardDest.textContent = exp.destinationName || '-';
      if (this.cardLocation) this.cardLocation.textContent = exp.storageLocationName || '-';
      if (this.cardTotalQty) this.cardTotalQty.textContent = `${total.toFixed(3)} ${unit}`;

      const refNum = exp.sampleCode || (exp.productionReferenceNumber ? `#${exp.productionReferenceNumber}` : null) || (exp.items && exp.items[0]?.sampleCode) || '—';
      if (this.cardRef) this.cardRef.textContent = refNum;

      const batch = exp.batchNumber || (exp.items && exp.items.map(i => i.batchNumber).filter(Boolean).join(', ')) || '—';
      if (this.cardBatch) this.cardBatch.textContent = batch;

      const poInfo = exp.manufactureNumber || exp.productionOrderNumber || (exp.productionOrderId ? `PO-${exp.productionOrderId}` : '—');
      if (this.cardPoInfo) this.cardPoInfo.textContent = poInfo;

      if (this.cardDate) {
        this.cardDate.textContent = this.formatDateTimeDisplay(exp.exportDate || exp.transactionDate);
      }
    }

    toDateTimeLocalValue(dtString) {
      if (!dtString) return '';
      const str = String(dtString).trim();
      // If UTC timestamp with Z or timezone offset, convert to local YYYY-MM-DDTHH:mm
      if (str.endsWith('Z') || /[+-]\d{2}:\d{2}$/.test(str)) {
        const d = new Date(str);
        if (!isNaN(d.getTime())) {
          const pad = (n) => String(n).padStart(2, '0');
          return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
        }
      }
      return str.substring(0, 16);
    }

    setInputLock(el, isLocked) {
      if (!el) return;
      el.readOnly = !!isLocked;
      if (isLocked) {
        el.classList.add('trans-readonly');
      } else {
        el.classList.remove('trans-readonly');
      }
    }

    showFormStepForExport(exp) {
      this.currentExport = exp;
      this.currentPo = null;
      this.destQtyUserEdited = false;

      if (this.stepPoEntry) this.stepPoEntry.style.display = 'none';
      if (this.stepSuccess) this.stepSuccess.style.display = 'none';
      if (this.stepForm) this.stepForm.style.display = 'block';

      const companyName = exp.clientName || 'عميل';
      const destination = exp.destinationName || 'وجهة العميل';
      const isFinished = exp.exportType === 'FINISHED_PRODUCT';
      const typeLabel = isFinished ? 'منتج نهائي' : 'مواد خام';
      const matName = exp.materialType || exp.materialName || (exp.items && exp.items[0]?.materialName) || 'بضاعة';
      const totalQtyNum = Number(exp.totalExportQuantity || exp.originalExportQuantity || 0);
      const totalQty = totalQtyNum.toFixed(3);
      const unit = exp.unit || 'كجم';

      const refOrSample = exp.sampleCode || (exp.items && exp.items[0]?.sampleCode);
      const batchOrMfg = exp.manufactureNumber || exp.batchNumber || (exp.items && exp.items[0]?.batchNumber);
      const refBatchText = [refOrSample, batchOrMfg].filter(Boolean).join(' / ') || '—';

      // Section A: Warehouse Export Information (Read-only, Full Export Quantity)
      if (this.summaryPo) this.summaryPo.textContent = exp.exportTransactionNumber;
      if (this.summaryExportType) this.summaryExportType.textContent = typeLabel;
      if (this.summaryMaterial) this.summaryMaterial.textContent = matName;
      if (this.summaryRefBatch) this.summaryRefBatch.textContent = refBatchText;
      if (this.summaryTotalQty) this.summaryTotalQty.textContent = `${totalQty} ${unit}`;
      if (this.summaryUnit) this.summaryUnit.textContent = unit;
      if (this.summarySupplier) this.summarySupplier.textContent = `${companyName} (${destination})`;
      if (this.summaryDestination) this.summaryDestination.textContent = destination;
      if (this.summarySource) this.summarySource.textContent = exp.storageLocationName ? `مستودع: ${exp.storageLocationName}` : 'Face stone (المستودع الرئيسي)';

      if (this.netWeightDisplay) this.netWeightDisplay.value = totalQty;
      if (this.netWeightUnit) this.netWeightUnit.textContent = unit;
      if (this.quantityDisplay) this.quantityDisplay.value = totalQty;
      if (this.quantityUnitDisplay) this.quantityUnitDisplay.textContent = unit;
      if (this.wbDestUnit) this.wbDestUnit.textContent = unit;

      // Render Read-only Export Items Table
      this.renderExportItemsTable(exp.items || [], unit);

      // Optional Project Code - auto-select if project matches destination
      if (this.projectCodeSelect) {
        let matched = '';
        if (destination) {
          for (let i = 0; i < this.projectCodeSelect.options.length; i++) {
            const opt = this.projectCodeSelect.options[i];
            if (opt.value && opt.textContent.includes(destination)) {
              matched = opt.value;
              break;
            }
          }
        }
        this.projectCodeSelect.value = matched;
      }

      // Daily Supply Export Number display
      if (this.dailyPoDisplay) this.dailyPoDisplay.value = exp.exportTransactionNumber;

      // Section D: Prepopulated & Read-only Company / Destination
      if (this.companyInput) {
        this.companyInput.value = companyName;
        this.companyInput.readOnly = true;
      }
      if (this.destinationInput) {
        this.destinationInput.value = destination;
        this.destinationInput.readOnly = true;
      }

      // Material Type
      if (this.materialSelect) {
        const matLower = (matName || '').toLowerCase();
        this.materialSelect.value = matLower.includes('slurry') ? 'slurry' : 'powder';
      }

      // Transaction Number
      if (this.txNumberInput) {
        this.txNumberInput.value = (exp.transactionNumber || 1);
      }

      // Section B: Retrieve Internal Weighbridge Records from Warehouse Export
      const hasWeights = exp.internalLoadedWeight != null && exp.internalEmptyWeight != null && Number(exp.internalLoadedWeight) > Number(exp.internalEmptyWeight);
      this.hasLockedInternalWb = hasWeights;

      if (this.wbInternalCodeInput) {
        const refVal = exp.weighbridgeReference || '';
        this.wbInternalCodeInput.value = refVal;
        this.setInputLock(this.wbInternalCodeInput, !!refVal);
        if (this.wbIntCodeLock) this.wbIntCodeLock.style.display = refVal ? 'inline-block' : 'none';
      }

      if (this.wbIntLoaded) {
        this.wbIntLoaded.value = exp.internalLoadedWeight != null ? Number(exp.internalLoadedWeight).toFixed(3) : '';
        this.setInputLock(this.wbIntLoaded, hasWeights);
      }
      if (this.wbIntEmpty) {
        this.wbIntEmpty.value = exp.internalEmptyWeight != null ? Number(exp.internalEmptyWeight).toFixed(3) : '';
        this.setInputLock(this.wbIntEmpty, hasWeights);
      }

      // Compute / Display Internal Net Weight
      let intNet = exp.internalNetWeight != null
        ? Number(exp.internalNetWeight)
        : (hasWeights ? (Number(exp.internalLoadedWeight) - Number(exp.internalEmptyWeight)) : 0);

      if (this.wbIntNet) this.wbIntNet.value = intNet > 0 ? intNet.toFixed(3) : '0.000';
      if (this.internalNetDisplay) this.internalNetDisplay.value = intNet > 0 ? intNet.toFixed(3) : '0.000';

      // Internal Weighbridge Loaded Departure Date & Time
      const depSource = exp.internalWeighingTime || exp.transactionDate;
      const depLocal = this.toDateTimeLocalValue(depSource);
      if (this.wbIntLoadedTime) {
        this.wbIntLoadedTime.value = depLocal;
        this.setInputLock(this.wbIntLoadedTime, !!exp.internalWeighingTime);
        if (this.wbIntTimeLock) this.wbIntTimeLock.style.display = exp.internalWeighingTime ? 'inline-block' : 'none';
      }
      if (this.departureDisplay) {
        this.departureDisplay.value = depLocal ? this.formatDateTimeDisplay(depLocal) : '—';
      }

      // Section C: Destination Weighbridge Quantity defaulted STRICTLY from Internal Weighbridge Net Weight
      if (this.wbDestQuantity) {
        this.wbDestQuantity.value = intNet > 0 ? intNet.toFixed(3) : '';
      }

      // Section D: Manual Arrival Time MUST start blank (independent of weighbridge!)
      if (this.arrivalInput) {
        this.arrivalInput.value = '';
      }
      if (this.shippingTimeDisplay) this.shippingTimeDisplay.textContent = '—';
      if (this.bolShippingTimeDisplay) this.bolShippingTimeDisplay.value = '';

      // Set default Shipment Date only (never Arrival Time)
      this.setDefaultTimestamps();

      // Recalculate weights & shipping duration
      this.recalculateAllWeights();
      this.recalculateShippingTime();
      this.hideAlert();
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }

    renderExportItemsTable(items, unit = 'كجم') {
      if (!this.exportItemsSection || !this.exportItemsTbody) return;

      if (!Array.isArray(items) || items.length === 0) {
        this.exportItemsSection.style.display = 'none';
        return;
      }

      this.exportItemsSection.style.display = 'block';
      this.exportItemsTbody.innerHTML = '';

      items.forEach((item, idx) => {
        const exportedQty = Number(item.quantity || item.originalExportQuantity || 0).toFixed(3);
        const refOrBatch = [item.sampleCode, item.batchNumber || item.manufactureNumber].filter(Boolean).join(' / ') || '—';

        const tr = document.createElement('tr');
        tr.id = `trans-item-row-${item.id}`;
        tr.innerHTML = `
          <td style="padding: 8px 10px; border: 1px solid #E2E8F0;">${idx + 1}</td>
          <td style="padding: 8px 10px; border: 1px solid #E2E8F0; font-weight: 700; color: #1E3A8A;">${this.escapeHtml(item.materialName || 'خامة')}</td>
          <td style="padding: 8px 10px; border: 1px solid #E2E8F0; font-family: monospace;">${this.escapeHtml(refOrBatch)}</td>
          <td style="padding: 8px 10px; border: 1px solid #E2E8F0; font-family: monospace; font-weight: 800; color: #059669;">${exportedQty}</td>
          <td style="padding: 8px 10px; border: 1px solid #E2E8F0; color: #475569;">${this.escapeHtml(unit)}</td>
        `;
        this.exportItemsTbody.appendChild(tr);
      });
    }

    showPoEntryStep() {
      if (this.stepPoEntry) this.stepPoEntry.style.display = 'block';
      if (this.stepForm) this.stepForm.style.display = 'none';
      if (this.stepSuccess) this.stepSuccess.style.display = 'none';
      if (this.poErrorAlert) this.poErrorAlert.style.display = 'none';
      if (this.exportSearchFilter) this.exportSearchFilter.value = '';
      this.loadEligibleExports();
    }

    setDefaultTimestamps() {
      const now = new Date();
      const pad = (n) => String(n).padStart(2, '0');
      const nowLocal = `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}T${pad(now.getHours())}:${pad(now.getMinutes())}`;

      if (this.txDateInput && !this.txDateInput.value) {
        this.txDateInput.value = nowLocal;
      }

      const formatted = this.formatDateTimeDisplay(this.txDateInput?.value || nowLocal);
      if (this.shipDateDisplay) this.shipDateDisplay.value = formatted;

      const depStr = this.wbIntLoadedTime?.value ? this.formatDateTimeDisplay(this.wbIntLoadedTime.value) : '—';
      if (this.departureDisplay) this.departureDisplay.value = depStr;
    }

    formatDateTimeDisplay(dtString) {
      if (!dtString) return '—';
      try {
        const d = new Date(dtString);
        return d.toLocaleString('ar-EG', {
          year: 'numeric',
          month: 'short',
          day: 'numeric',
          hour: '2-digit',
          minute: '2-digit'
        });
      } catch {
        return dtString;
      }
    }

    async handlePoLookup() {
      // Warehouse Export is the ONLY source for transportation operations
      if (!this.selectedExport) {
        const val = this.exportSelect?.value;
        if (val) {
          this.onExportSelected(val);
        }
      }

      if (!this.selectedExport) {
        this.showPoError('إذن الصرف مطلوب', 'يرجى اختيار إذن صرف مستودع معتمد ومتاح للنقل للمتابعة.');
        return;
      }

      this.showFormStepForExport(this.selectedExport);
    }

    showPoError(title, desc) {
      if (this.poErrorTitle) this.poErrorTitle.textContent = title;
      if (this.poErrorDesc) this.poErrorDesc.textContent = desc;
      if (this.poErrorAlert) this.poErrorAlert.style.display = 'flex';
      this.exportSelect?.focus();
    }

    setPoLookupLoading(isLoading) {
      if (this.poContinueBtn) this.poContinueBtn.disabled = isLoading;
      if (this.poSpinner) this.poSpinner.style.display = isLoading ? 'inline-block' : 'none';
      if (this.poContinueText) this.poContinueText.textContent = isLoading ? 'جاري التحقق...' : 'Continue';
    }

    /**
     * Weight Calculations:
     * - Full Exported Quantity = Complete quantity from Warehouse Export (Read-only)
     * - Internal Net Weight = Internal Gross Weight - Internal Tare Weight (or retrieved DB InternalNetWeight)
     * - Destination Weighbridge Quantity = Single input, defaulted to Internal Net Weight
     * - Waste / Discrepancy = ABS(Internal Net Weight - Destination Weighbridge Quantity)
     */
    recalculateAllWeights() {
      const intLoaded = parseFloat(this.wbIntLoaded?.value);
      const intEmpty = parseFloat(this.wbIntEmpty?.value);
      const hasIntLoaded = !isNaN(intLoaded) && intLoaded > 0;
      const hasIntEmpty = !isNaN(intEmpty) && intEmpty >= 0;

      // 1. Internal Net Weight
      let intNet = 0;
      if (hasIntLoaded && hasIntEmpty && intLoaded > intEmpty) {
        intNet = intLoaded - intEmpty;
      } else if (this.currentExport?.internalNetWeight != null && Number(this.currentExport.internalNetWeight) > 0) {
        intNet = Number(this.currentExport.internalNetWeight);
      }

      const intNetStr = intNet > 0 ? intNet.toFixed(3) : '0.000';
      if (this.wbIntNet) this.wbIntNet.value = intNetStr;
      if (this.internalNetDisplay) this.internalNetDisplay.value = intNetStr;

      // 2. Default Destination Weighbridge Quantity from Internal Net Weight if user hasn't manually edited it
      if (this.wbDestQuantity && !this.destQtyUserEdited && intNet > 0 && !this.editingTxId) {
        this.wbDestQuantity.value = intNet.toFixed(3);
      }

      const destQty = parseFloat(this.wbDestQuantity?.value);
      const validDestQty = (!isNaN(destQty) && destQty > 0) ? destQty : 0;
      if (this.externalNetDisplay) this.externalNetDisplay.value = validDestQty.toFixed(3);

      // 3. Full Exported Quantity (strictly read-only from Warehouse Export or existing record)
      const exportQty = this.currentExport
        ? Number(this.currentExport.totalExportQuantity || this.currentExport.originalExportQuantity || 0)
        : (this.editingTx ? Number(this.editingTx.netWeight || this.editingTx.exportedQuantity || 0) : 0);

      if (this.netWeightDisplay) this.netWeightDisplay.value = exportQty.toFixed(3);
      if (this.quantityDisplay) this.quantityDisplay.value = exportQty.toFixed(3);

      // 4. Discrepancy / Waste = ABS(Internal Net - Destination Quantity)
      const waste = (intNet > 0 && validDestQty > 0) ? Math.abs(intNet - validDestQty) : 0;
      if (this.wasteDisplay) this.wasteDisplay.value = waste.toFixed(3);
    }

    /**
     * Shipping Duration Calculation:
     * Shipping Duration = Manual Arrival Time - Loaded Internal Weighbridge Departure Time
     * Displayed in hours and minutes.
     */
    recalculateShippingTime() {
      const startTimeVal = this.wbIntLoadedTime?.value;
      const endTimeVal = this.arrivalInput?.value;

      if (this.arrivalError) {
        this.arrivalError.textContent = '';
        this.arrivalError.style.display = 'none';
      }

      if (!startTimeVal || !endTimeVal) {
        if (this.shippingTimeDisplay) this.shippingTimeDisplay.textContent = '—';
        if (this.bolShippingTimeDisplay) this.bolShippingTimeDisplay.value = '';
        if (this.shippingTimeError) this.shippingTimeError.style.display = 'none';
        return;
      }

      const start = new Date(startTimeVal).getTime();
      const end = new Date(endTimeVal).getTime();

      if (isNaN(start) || isNaN(end)) {
        if (this.shippingTimeDisplay) this.shippingTimeDisplay.textContent = '—';
        if (this.bolShippingTimeDisplay) this.bolShippingTimeDisplay.value = '';
        return;
      }

      if (end < start) {
        const errMsg = 'وقت الوصول لا يمكن أن يكون قبل وقت المغادرة المسجل في الميزان الداخلي.';
        if (this.shippingTimeDisplay) this.shippingTimeDisplay.textContent = 'خطأ في التوقيت';
        if (this.bolShippingTimeDisplay) this.bolShippingTimeDisplay.value = 'خطأ في التوقيت';
        if (this.shippingTimeError) {
          this.shippingTimeError.textContent = errMsg;
          this.shippingTimeError.style.display = 'block';
        }
        if (this.arrivalError) {
          this.arrivalError.textContent = errMsg;
          this.arrivalError.style.display = 'block';
        }
      } else {
        if (this.shippingTimeError) this.shippingTimeError.style.display = 'none';
        const diffMs = end - start;
        const totalMinutes = Math.round(diffMs / (1000 * 60));
        const hours = Math.floor(totalMinutes / 60);
        const mins = totalMinutes % 60;

        const pad = (n) => String(n).padStart(2, '0');
        const formattedTime = `${hours} ساعة و ${mins} دقيقة (${pad(hours)}:${pad(mins)})`;

        if (this.shippingTimeDisplay) this.shippingTimeDisplay.textContent = formattedTime;
        if (this.bolShippingTimeDisplay) this.bolShippingTimeDisplay.value = formattedTime;
      }
    }

    validateForm() {
      let isValid = true;
      this.clearAllFieldErrors();

      // SECTION B: Internal Weighbridge Validations
      const hasLockedNetOnly = this.currentExport?.internalNetWeight != null && Number(this.currentExport.internalNetWeight) > 0 && !this.hasLockedInternalWb;
      if (!this.hasLockedInternalWb && !hasLockedNetOnly) {
        const intLoaded = parseFloat(this.wbIntLoaded?.value);
        const intEmpty = parseFloat(this.wbIntEmpty?.value);
        if (isNaN(intLoaded) || intLoaded <= 0) {
          this.setFieldError(this.wbIntLoaded, 'الوزن الداخلي قائم مطلوب ويجب أن يكون أكبر من الصفر.');
          isValid = false;
        }
        if (isNaN(intEmpty) || intEmpty <= 0) {
          this.setFieldError(this.wbIntEmpty, 'الوزن الداخلي فارغ مطلوب ويجب أن يكون أكبر من الصفر.');
          isValid = false;
        }
        if (!isNaN(intLoaded) && !isNaN(intEmpty) && intLoaded <= intEmpty) {
          this.setFieldError(this.wbIntLoaded, 'الوزن الداخلي قائم يجب أن يكون أكبر من الوزن الداخلي فارغ.');
          isValid = false;
        }
      }

      if (!this.wbIntLoadedTime?.value) {
        this.setFieldError(this.wbIntLoadedTime, 'تاريخ ووقت المغادرة من الميزان الداخلي مطلوب.');
        isValid = false;
      }

      // SECTION C: Destination Weighbridge Quantity (Single Input)
      const destQty = parseFloat(this.wbDestQuantity?.value);
      if (isNaN(destQty) || destQty <= 0) {
        this.setFieldError(this.wbDestQuantity, 'كمية ميزان الوجهة مطلوبة ويجب أن تكون أكبر من الصفر.');
        isValid = false;
      }

      // Weighbridge Attachment Check
      if (!this.wbAttachmentFile) {
        const hasExisting = this.editingTx && (this.editingTx.weighbridgeFileName || this.editingTx.weighbridgeAttachmentPath);
        if (!hasExisting) {
          this.setAttachmentError(this.wbAttachmentError, 'Attachment is required for this section. (مرفق قسم الميزان مطلوب)');
          isValid = false;
        }
      }

      // Shipment Date
      if (!this.txDateInput?.value) {
        this.setFieldError(this.txDateInput, 'تاريخ الشحنة مطلوب.');
        isValid = false;
      }

      // Daily Supply Mandatory Attachment Check
      if (!this.dsAttachmentFile) {
        const hasExisting = this.editingTx && (this.editingTx.dailySupplyFileName || this.editingTx.dailySupplyAttachmentPath);
        if (!hasExisting) {
          this.setAttachmentError(this.dsAttachmentError, 'Attachment is required for this section. (مرفق قسم يومية التوريد مطلوب)');
          isValid = false;
        }
      }

      // SECTION D: Transportation Info & Arrival Time
      // Manual Arrival Time (Independent of Weighbridge)
      if (!this.arrivalInput?.value) {
        this.setFieldError(this.arrivalInput, 'وقت الوصول مطلوب ويجب إدخاله يدوياً.');
        isValid = false;
      }

      // Shipping Duration Check: Arrival Time >= Loaded Departure Time
      const startTimeVal = this.wbIntLoadedTime?.value;
      const endTimeVal = this.arrivalInput?.value;
      if (startTimeVal && endTimeVal) {
        const start = new Date(startTimeVal).getTime();
        const end = new Date(endTimeVal).getTime();
        if (end < start) {
          const errMsg = 'وقت الوصول لا يمكن أن يكون قبل وقت المغادرة المسجل في الميزان الداخلي.';
          this.setFieldError(this.arrivalInput, errMsg);
          if (this.shippingTimeError) {
            this.shippingTimeError.textContent = errMsg;
            this.shippingTimeError.style.display = 'block';
          }
          isValid = false;
        }
      }

      // Material Type
      const mat = this.materialSelect?.value;
      if (!mat || (mat !== 'powder' && mat !== 'slurry')) {
        this.setFieldError(this.materialSelect, 'يرجى اختيار نوع الخامة (powder أو slurry فقط).');
        isValid = false;
      }

      // Car Number
      if (!this.carInput?.value?.trim()) {
        this.setFieldError(this.carInput, 'رقم السيارة مطلوب.');
        isValid = false;
      }

      // Driver
      if (!this.driverSelect?.value?.trim()) {
        this.setFieldError(this.driverSelect, 'يرجى اختيار السائق من القائمة المعتمدة.');
        isValid = false;
      }

      // Delivery Status Checklist
      const isSafe = this.statusSafeCheckbox?.checked;
      const isIntact = this.statusIntactCheckbox?.checked;
      if (!isSafe && !isIntact) {
        if (this.recStatusError) {
          this.recStatusError.textContent = 'حالة الاستلام مطلوبة. يجب تحديد (safe أو intact أو كلاهما).';
          this.recStatusError.style.display = 'block';
        }
        isValid = false;
      }

      // Bill of Lading Mandatory Attachment Check
      if (!this.bolAttachmentFile) {
        const hasExisting = this.editingTx && (this.editingTx.billOfLadingFileName || this.editingTx.billOfLadingAttachmentPath);
        if (!hasExisting) {
          this.setAttachmentError(this.bolAttachmentError, 'Attachment is required for this section. (مرفق قسم بوليصة الشحن مطلوب)');
          isValid = false;
        }
      }

      // Custody (Required decimal >= 0)
      const custodyVal = parseFloat(this.custodyInput?.value);
      if (isNaN(custodyVal) || custodyVal < 0) {
        this.setFieldError(this.custodyInput, 'العهدة مطلوبة ويجب إدخال قيمة رقمية صحيحة (صفر أو أكثر).');
        isValid = false;
      }

      return isValid;
    }

    setAttachmentError(el, msg) {
      if (el) {
        el.textContent = msg;
        el.style.display = 'block';
      }
    }

    async handleFormSubmit() {
      if (this.isSubmitting) return;

      if (!this.validateForm()) {
        this.showAlert('يرجى تصحيح الأخطاء الموضحة وتوفير المرفقات الإلزامية لكل قسم قبل الحفظ.', 'error');
        return;
      }

      this.setSubmitLoading(true);
      this.hideAlert();

      try {
        const formData = new FormData();

        const txNum = parseInt(this.txNumberInput?.value, 10) || 0;
        formData.append('transactionNumber', txNum);
        formData.append('transactionDate', this.txDateInput.value);
        formData.append('carNumber', this.carInput.value.trim());
        formData.append('driverName', this.driverSelect.value.trim());
        formData.append('shippingResponsible', this.shippingRespInput?.value?.trim() || DRIVER_SHIPPING_RESPONSIBLE_MAP[this.driverSelect.value.trim()] || '');
        formData.append('source', 'Face stone (Full Concrete Solutions)');
        
        if (this.currentExport) {
          formData.append('storageOperationId', this.currentExport.storageOperationId || this.currentExport.id);
          formData.append('exportTransactionNumber', this.currentExport.exportTransactionNumber);
          formData.append('exportType', this.currentExport.exportType || 'RAW_MATERIAL');
          formData.append('poNumber', this.currentExport.exportTransactionNumber);
          if (this.currentExport.productionOrderId) formData.append('productionOrderId', this.currentExport.productionOrderId);
          if (this.currentExport.productionProcessId) formData.append('productionProcessId', this.currentExport.productionProcessId);
          const mfg = this.currentExport.manufactureNumber || (this.currentExport.items && this.currentExport.items[0]?.manufactureNumber);
          if (mfg) formData.append('manufactureNumber', mfg);
          const batch = this.currentExport.batchNumber || (this.currentExport.items && this.currentExport.items[0]?.batchNumber);
          if (batch) formData.append('batchNumber', batch);
          const sample = this.currentExport.sampleCode || (this.currentExport.items && this.currentExport.items[0]?.sampleCode);
          if (sample) formData.append('sampleCode', sample);
          if (this.currentExport.storageLocationId) formData.append('sourceStorageLocationId', this.currentExport.storageLocationId);
          if (this.currentExport.storageLocationName) formData.append('sourceStorageLocationName', this.currentExport.storageLocationName);
        } else if (this.editingTx) {
          if (this.editingTx.storageOperationId) formData.append('storageOperationId', this.editingTx.storageOperationId);
          formData.append('exportTransactionNumber', this.editingTx.exportTransactionNumber || this.editingTx.poNumber);
          formData.append('exportType', this.editingTx.exportType || 'RAW_MATERIAL');
          formData.append('poNumber', this.editingTx.exportTransactionNumber || this.editingTx.poNumber);
        }

        // Optional Project Code
        if (this.projectCodeSelect && this.projectCodeSelect.value) {
          const selectedOpt = this.projectCodeSelect.options[this.projectCodeSelect.selectedIndex];
          formData.append('projectCodeId', this.projectCodeSelect.value);
          const codeVal = selectedOpt?.getAttribute('data-code') || '';
          if (codeVal) formData.append('projectCode', codeVal);
        }

        formData.append('destination', this.destinationInput?.value || this.currentExport?.destinationName || 'Cairo Factory');
        formData.append('materialType', this.materialSelect.value.trim());

        // Section B: Internal Weighbridge Weights & Departure Time
        if (this.wbIntEmpty?.value) formData.append('weightBeforeLoading', this.wbIntEmpty.value);
        if (this.wbIntLoaded?.value) formData.append('weightWhenExitingFactory', this.wbIntLoaded.value);
        if (this.wbInternalCodeInput?.value?.trim()) formData.append('internalWeighbridgeCode', this.wbInternalCodeInput.value.trim());
        if (this.wbIntLoadedTime?.value) {
          formData.append('internalLoadedWeightTime', this.wbIntLoadedTime.value);
          formData.append('departureTime', this.wbIntLoadedTime.value);
        }

        // Section C: Destination Weighbridge Quantity (Single Input)
        const destQtyVal = this.wbDestQuantity?.value || '0';
        formData.append('destinationQuantity', destQtyVal);
        formData.append('externalNetWeight', destQtyVal);

        // Section D: Manual Arrival Time (Independent of Weighbridge)
        if (this.arrivalInput?.value) {
          formData.append('arrivalTime', this.arrivalInput.value);
        }

        // Driver Phone
        if (this.driverPhoneInput?.value?.trim()) {
          formData.append('driverPhone', this.driverPhoneInput.value.trim());
        }

        // Supervisors & Recipient
        formData.append('shippingSupervisor', 'محمد ناجح');
        formData.append('departmentSupervisor', 'ازهر محمد');

        // Checklist Delivery Status
        const checklist = [];
        if (this.statusSafeCheckbox?.checked) checklist.push('safe');
        if (this.statusIntactCheckbox?.checked) checklist.push('intact');
        formData.append('receivingStatus', checklist.join(', '));

        if (this.recNameInput?.value?.trim()) {
          formData.append('recipientName', this.recNameInput.value.trim());
        }
        if (this.recTitleSelect?.value?.trim()) {
          formData.append('recipientTitle', this.recTitleSelect.value.trim());
        }
        if (this.recDateInput?.value) {
          formData.append('receivedDate', this.recDateInput.value);
        }

        // Section 4: Custody (العهدة), Ikramiya & Notes
        const custodyAmount = parseFloat(this.custodyInput?.value) || 0;
        formData.append('custodyAmount', custodyAmount);

        if (this.ikramiyaInput?.value) {
          formData.append('ikramiya', parseFloat(this.ikramiyaInput.value) || 0);
        }
        if (this.notesInput?.value?.trim()) {
          formData.append('notes', this.notesInput.value.trim());
        }

        // 3 Separate Mandatory Section Attachments
        if (this.wbAttachmentFile) {
          formData.append('weighbridgeAttachment', this.wbAttachmentFile);
        }
        if (this.dsAttachmentFile) {
          formData.append('dailySupplyAttachment', this.dsAttachmentFile);
        }
        if (this.bolAttachmentFile) {
          formData.append('billOfLadingAttachment', this.bolAttachmentFile);
          formData.append('invoiceFile', this.bolAttachmentFile); // Backwards compatibility
        }

        let res;
        const isResubmit = !!this.editingTxId;
        if (isResubmit) {
          res = await window.ChatApi?.resubmitTransportation(this.editingTxId, formData);
        } else {
          res = await window.ChatApi?.submitTransportationTransaction(formData);
        }

        if (res && res.success && res.data) {
          this.editingTxId = null;
          this.editingTx = null;
          if (this.submitBtnText) this.submitBtnText.textContent = 'تسجيل واعتماد الحركة';
          this.showSuccessStep(res.data, isResubmit);
          this.loadRecentTransactions();
          this.loadConfig();
        } else {
          const msg = res?.message || 'حدث خطأ أثناء حفظ حركة النقل.';
          this.showAlert(msg, 'error');
        }
      } catch (err) {
        console.error('Error submitting transportation transaction:', err);
        this.showAlert('حدث خطأ في الاتصال بالخادم أثناء حفظ الحركة.', 'error');
      } finally {
        this.setSubmitLoading(false);
      }
    }

    showSuccessStep(txData, isResubmit = false) {
      if (this.stepPoEntry) this.stepPoEntry.style.display = 'none';
      if (this.stepForm) this.stepForm.style.display = 'none';
      if (this.stepSuccess) this.stepSuccess.style.display = 'block';

      if (this.successTxNumber) this.successTxNumber.textContent = `#${txData.transactionNumber}`;
      if (this.successPoNumber) this.successPoNumber.textContent = txData.poNumber;
      if (this.successCompany) this.successCompany.textContent = txData.companyName || this.currentPo?.supplier || 'FaceStone Partner';
      if (this.successDestination) this.successDestination.textContent = txData.destination;
      if (this.successMaterial) this.successMaterial.textContent = txData.materialType;
      const unit = txData.unit || 'كجم';
      if (this.successIntWeight) this.successIntWeight.textContent = `${Number(txData.internalWeight || 0).toFixed(3)} ${unit}`;
      if (this.successExtWeight) this.successExtWeight.textContent = `${Number(txData.externalNetWeight || 0).toFixed(3)} ${unit}`;
      if (this.successNetWeight) this.successNetWeight.textContent = `${Number(txData.netWeight || txData.quantity || 0).toFixed(3)} ${unit}`;
      if (this.successWaste) this.successWaste.textContent = `${Number(txData.wasteQuantity || 0).toFixed(3)} ${unit}`;

      if (this.successShippingTime) {
        const mins = txData.shippingDurationMinutes;
        if (mins !== null && mins !== undefined) {
          const h = Math.floor(mins / 60);
          const m = mins % 60;
          this.successShippingTime.textContent = `${h} ساعة و ${m} دقيقة`;
        } else {
          this.successShippingTime.textContent = '—';
        }
      }

      if (this.stepSuccess) {
        let cmNotice = this.stepSuccess.querySelector('.cm-success-notice');
        if (!cmNotice) {
          cmNotice = document.createElement('div');
          cmNotice.className = 'cm-success-notice';
          cmNotice.style.cssText = 'background: #eff6ff; border: 1px solid #bfdbfe; color: #1e40af; border-radius: 8px; padding: 12px 16px; margin: 16px 0; text-align: center; font-weight: 700;';
          const sub = this.stepSuccess.querySelector('.trans-success-sub');
          if (sub && sub.parentNode) {
            sub.parentNode.insertBefore(cmNotice, sub.nextSibling);
          }
        }
        if (isResubmit) {
          cmNotice.innerHTML = '🔄 <strong>تمت إعادة تقديم الطلب بنجاح</strong> — عاد الطلب إلى قائمة انتظار التحكم والمراقبة (PENDING) للمراجعة والتدقيق.';
        } else {
          cmNotice.innerHTML = '✅ <strong>تم اعتماد حركة النقل تلقائياً بنجاح</strong> — تم تحديث رصيد إذن الصرف وترحيل السجل مباشرة.';
        }
      }

      this.stepSuccess.scrollIntoView({ behavior: 'smooth' });
    }

    async loadRecentTransactions() {
      if (!this.recentTableBody) return;
      this.recentTableBody.innerHTML = '<tr><td colspan="17" class="trans-empty-row">جاري تحميل سجل الحركات...</td></tr>';

      try {
        const res = await window.ChatApi?.getRecentTransportationTransactions(50);
        if (res && res.success && res.data) {
          this.allRecentRecords = res.data;
          this.applyTableFilters();
        } else {
          this.allRecentRecords = [];
          this.recentTableBody.innerHTML = '<tr><td colspan="17" class="trans-empty-row">لا توجد حركات مسجلة حالياً.</td></tr>';
        }
      } catch (err) {
        console.error('Failed to load recent transportation records:', err);
        this.recentTableBody.innerHTML = '<tr><td colspan="17" class="trans-empty-row error">تعذر تحميل السجل. يرجى إعادة المحاولة.</td></tr>';
      }
    }

    applyTableFilters() {
      if (!this.allRecentRecords) return;
      const search = (this.tableSearchInput?.value || '').trim().toLowerCase();
      const exportType = this.filterExportType?.value || 'all';
      const projectCode = this.filterProjectCode?.value || 'all';
      const status = this.filterStatus?.value || 'all';

      const filtered = this.allRecentRecords.filter(tx => {
        // Search
        if (search) {
          const matchTx = `#${tx.transactionNumber}`.toLowerCase().includes(search) || `${tx.transactionNumber}`.includes(search);
          const matchExp = (tx.exportTransactionNumber || tx.poNumber || '').toLowerCase().includes(search);
          const matchCar = (tx.carNumber || '').toLowerCase().includes(search);
          const matchDriver = (tx.driverName || '').toLowerCase().includes(search);
          const matchShippingResp = (tx.shippingResponsible || DRIVER_SHIPPING_RESPONSIBLE_MAP[tx.driverName] || '').toLowerCase().includes(search);
          const matchPrj = (tx.projectCode || '').toLowerCase().includes(search) || (tx.projectName || '').toLowerCase().includes(search);
          const matchMat = (tx.materialType || '').toLowerCase().includes(search);
          const matchDest = (tx.destination || '').toLowerCase().includes(search);
          if (!matchTx && !matchExp && !matchCar && !matchDriver && !matchShippingResp && !matchPrj && !matchMat && !matchDest) {
            return false;
          }
        }

        // Export Type
        if (exportType !== 'all') {
          if (tx.exportType !== exportType) return false;
        }

        // Project Code
        if (projectCode !== 'all') {
          if (projectCode === 'none') {
            if (tx.projectCode && tx.projectCode !== 'Not Assigned' && tx.projectCode !== 'غير محدد') return false;
          } else {
            if (tx.projectCode !== projectCode) return false;
          }
        }

        // Status
        if (status !== 'all') {
          const st = (tx.approvalStatus || 'APPROVED').toUpperCase();
          if (st !== status) return false;
        }

        return true;
      });

      this.renderRecentTable(filtered);
    }

    renderRecentTable(records) {
      if (!this.recentTableBody) return;
      if (!records || records.length === 0) {
        this.recentTableBody.innerHTML = '<tr><td colspan="17" class="trans-empty-row">لا توجد حركات مطابقة لشروط البحث والفلترة.</td></tr>';
        return;
      }

      const rowsHtml = records.map(tx => {
        const netWeight = Number(tx.netWeight || tx.quantity || 0).toFixed(3);
        const unit = tx.unit || 'كجم';
        const dateStr = this.formatDateTimeDisplay(tx.transactionDate);
        const arrivalStr = tx.arrivalTime ? this.formatDateTimeDisplay(tx.arrivalTime) : '—';
        let durationStr = '—';
        if (tx.shippingDurationMinutes !== null && tx.shippingDurationMinutes !== undefined) {
          const h = Math.floor(tx.shippingDurationMinutes / 60);
          const m = tx.shippingDurationMinutes % 60;
          durationStr = `${h} س ${m} د`;
        }
        const isFinished = tx.exportType === 'FINISHED_PRODUCT';
        const typeBadge = isFinished 
          ? '<span class="trans-tag-badge" style="background:#EFF6FF; color:#1D4ED8; font-weight:700;">منتج نهائي</span>'
          : '<span class="trans-tag-badge" style="background:#ECFDF5; color:#047857; font-weight:700;">مواد خام</span>';

        const prjCode = tx.projectCode && tx.projectCode !== 'Not Assigned' && tx.projectCode !== 'غير محدد'
          ? `<span class="trans-tag-badge" style="background:#EEF2FF; color:#4338CA; font-weight:700;" title="${this.escapeHtml(tx.projectName || '')}">${this.escapeHtml(tx.projectCode)}</span>`
          : '<span style="color:#94A3B8; font-size:0.85rem;">غير محدد</span>';

        const refOrBatch = tx.manufactureNumber || tx.batchNumber || tx.sampleCode || '—';

        let approvalBadge = '';
        const st = (tx.approvalStatus || 'APPROVED').toUpperCase();
        if (st === 'APPROVED') {
          approvalBadge = '<span class="cm-badge cm-badge-approved">✓ معتمد</span>';
        } else if (st === 'REJECTED') {
          const reasonText = tx.rejectionReason ? `<div style="font-size:0.75rem; color:#dc2626; margin-top:2px;">السبب: ${this.escapeHtml(tx.rejectionReason)}</div>` : '';
          approvalBadge = `
            <div>
              <span class="cm-badge cm-badge-rejected">✕ مرفوض</span>
              ${reasonText}
            </div>
          `;
        } else {
          approvalBadge = '<span class="cm-badge cm-badge-pending">⏳ قيد مراجعة الرقابة</span>';
        }

        let actions = '';
        if (st === 'REJECTED') {
          actions = `<button type="button" class="trans-edit-request-btn" data-id="${tx.id}" style="display:inline-flex; align-items:center; gap:4px; padding:3px 8px; font-size:0.75rem; font-weight:700; background:#2563eb; color:#fff; border:none; border-radius:4px; cursor:pointer;" title="تعديل بيانات الطلب الأصلي وإعادة تقديمه">✏️ تعديل الطلب</button>`;
        } else {
          actions = `<span style="color:#64748B; font-size:0.82rem;">—</span>`;
        }

        const shippingResp = tx.shippingResponsible || DRIVER_SHIPPING_RESPONSIBLE_MAP[tx.driverName] || '—';

        return `
          <tr>
            <td class="font-numeric" style="font-weight: 800; color: #2563EB;">#${tx.transactionNumber}</td>
            <td class="font-numeric" dir="ltr" style="font-weight: 700; color: #1E40AF;">${this.escapeHtml(tx.exportTransactionNumber || tx.poNumber)}</td>
            <td>${typeBadge}</td>
            <td><strong style="color:#0F172A;">${this.escapeHtml(tx.materialType || '—')}</strong></td>
            <td class="font-numeric">${this.escapeHtml(refOrBatch)}</td>
            <td class="font-numeric" style="font-weight: 800; color: #16A34A;">${netWeight}</td>
            <td style="color:#64748B;">${this.escapeHtml(unit)}</td>
            <td>${prjCode}</td>
            <td class="font-numeric">${this.escapeHtml(tx.carNumber)}</td>
            <td>${this.escapeHtml(tx.driverName)}</td>
            <td><strong style="color: #1E3A8A;">${this.escapeHtml(shippingResp)}</strong></td>
            <td>${this.escapeHtml(tx.destination)}</td>
            <td class="font-numeric">${dateStr}</td>
            <td class="font-numeric">${arrivalStr}</td>
            <td class="font-numeric" style="font-weight: 700; color: #1E40AF;">${durationStr}</td>
            <td>${approvalBadge}</td>
            <td>${actions}</td>
          </tr>
        `;
      }).join('');

      this.recentTableBody.innerHTML = rowsHtml;

      this.recentTableBody.querySelectorAll('.trans-edit-request-btn').forEach(btn => {
        btn.addEventListener('click', (e) => {
          const txId = e.currentTarget.getAttribute('data-id');
          this.loadForEdit(txId);
        });
      });
    }

    async loadForEdit(txId) {
      if (!txId) return;
      try {
        this.showAlert('جاري تحميل بيانات الطلب للتعديل...', 'info');
        const res = await window.ChatApi?.getTransportationById(txId);
        if (!res || !res.success || !res.data) {
          this.showAlert(res?.message || 'تعذر تحميل بيانات الطلب المرفوض.', 'error');
          return;
        }

        const tx = res.data;
        this.editingTxId = tx.id;
        this.editingTx = tx;

        // Switch steps
        if (this.stepPoEntry) this.stepPoEntry.style.display = 'none';
        if (this.stepSuccess) this.stepSuccess.style.display = 'none';
        if (this.stepForm) this.stepForm.style.display = 'block';

        // Section 1: Summary Bar
        const isFinished = tx.exportType === 'FINISHED_PRODUCT';
        const typeLabel = isFinished ? 'منتج نهائي' : 'مواد خام';
        if (this.summaryPo) this.summaryPo.textContent = tx.exportTransactionNumber || tx.poNumber;
        if (this.summaryExportType) this.summaryExportType.textContent = typeLabel;
        if (this.summaryMaterial) this.summaryMaterial.textContent = tx.materialType || 'بضاعة';
        if (this.summaryRefBatch) {
          const ref = tx.sampleCode;
          const batch = tx.batchNumber || tx.manufactureNumber;
          this.summaryRefBatch.textContent = [ref, batch].filter(Boolean).join(' / ') || '—';
        }
        const unit = tx.unit || 'كجم';
        if (this.summaryTotalQty) this.summaryTotalQty.textContent = `${Number(tx.netWeight || 0).toFixed(3)} ${unit}`;
        if (this.summaryUnit) this.summaryUnit.textContent = unit;
        if (this.netWeightUnit) this.netWeightUnit.textContent = unit;
        if (this.quantityUnitDisplay) this.quantityUnitDisplay.textContent = unit;
        if (this.wbDestUnit) this.wbDestUnit.textContent = unit;
        if (this.summarySupplier) this.summarySupplier.textContent = `${tx.companyName || 'عميل'} (${tx.destination})`;
        if (this.summaryDestination) this.summaryDestination.textContent = tx.destination;
        if (this.summarySource) this.summarySource.textContent = tx.sourceStorageLocationName ? `مستودع: ${tx.sourceStorageLocationName}` : (tx.source || 'Face stone');

        // Section 2: Project Code (Optional)
        if (this.projectCodeSelect) {
          if (tx.projectCodeId) {
            this.projectCodeSelect.value = tx.projectCodeId;
          } else if (tx.projectCode) {
            const foundOpt = Array.from(this.projectCodeSelect.options).find(o => o.getAttribute('data-code') === tx.projectCode || o.value == tx.projectCode);
            if (foundOpt) {
              this.projectCodeSelect.value = foundOpt.value;
            } else {
              this.projectCodeSelect.value = '';
            }
          } else {
            this.projectCodeSelect.value = '';
          }
        }

        // Daily Supply Export Number display
        if (this.dailyPoDisplay) this.dailyPoDisplay.value = tx.exportTransactionNumber || tx.poNumber;

        // Section D: Prepopulated fields
        if (this.companyInput) this.companyInput.value = tx.companyName || '';
        if (this.destinationInput) this.destinationInput.value = tx.destination || '';
        if (this.sourceDisplay) this.sourceDisplay.value = tx.source || 'Face stone (Full Concrete Solutions)';

        // Populate fields
        if (this.txNumberInput) this.txNumberInput.value = tx.transactionNumber;
        if (this.txDateInput && tx.transactionDate) {
          this.txDateInput.value = this.toDateTimeLocalValue(tx.transactionDate);
          const formatted = this.formatDateTimeDisplay(this.txDateInput.value);
          if (this.shipDateDisplay) this.shipDateDisplay.value = formatted;
        }

        // Internal Weighbridge
        if (this.wbInternalCodeInput) this.wbInternalCodeInput.value = tx.internalWeighbridgeCode || '';
        if (this.wbIntEmpty) this.wbIntEmpty.value = tx.weightBeforeLoading ?? '';
        if (this.wbIntLoaded) this.wbIntLoaded.value = tx.weightWhenExitingFactory ?? '';

        const depSource = tx.internalLoadedWeightTime || tx.departureTime;
        if (this.wbIntLoadedTime) {
          this.wbIntLoadedTime.value = depSource ? this.toDateTimeLocalValue(depSource) : '';
          const val = this.formatDateTimeDisplay(this.wbIntLoadedTime.value);
          if (this.departureDisplay) this.departureDisplay.value = val;
        }

        // Destination Weighbridge Quantity (Single Input)
        if (this.wbDestQuantity) {
          const destQty = tx.externalNetWeight > 0 ? tx.externalNetWeight : (tx.internalWeight || 0);
          this.wbDestQuantity.value = destQty > 0 ? Number(destQty).toFixed(3) : '';
          this.destQtyUserEdited = true;
        }

        // Manual Arrival Time (Independent of Weighbridge)
        if (this.arrivalInput) {
          this.arrivalInput.value = tx.arrivalTime ? this.toDateTimeLocalValue(tx.arrivalTime) : '';
        }

        // Car & Driver
        if (this.carInput) this.carInput.value = tx.carNumber || '';
        if (this.driverSelect) {
          if (tx.driverName && !Array.from(this.driverSelect.options).some(o => o.value === tx.driverName)) {
            const opt = document.createElement('option');
            opt.value = tx.driverName;
            opt.textContent = tx.driverName;
            this.driverSelect.appendChild(opt);
          }
          this.driverSelect.value = tx.driverName || '';
          this.syncDriverComboFromSelect();
        }
        if (this.shippingRespInput) {
          this.shippingRespInput.value = tx.shippingResponsible || DRIVER_SHIPPING_RESPONSIBLE_MAP[tx.driverName] || '';
        }
        if (this.driverPhoneInput) this.driverPhoneInput.value = tx.driverPhone || '';
        if (this.materialSelect) this.materialSelect.value = tx.materialType || 'powder';

        // Recipient & Checklist
        if (this.recNameInput) this.recNameInput.value = tx.recipientName || '';
        if (this.recTitleSelect) this.recTitleSelect.value = tx.recipientTitle || '';
        if (this.recDateInput) this.recDateInput.value = tx.receivedDate ? tx.receivedDate.substring(0, 16) : '';

        const recSt = (tx.receivingStatus || '').toLowerCase();
        if (this.statusSafeCheckbox) this.statusSafeCheckbox.checked = recSt.includes('safe');
        if (this.statusIntactCheckbox) this.statusIntactCheckbox.checked = recSt.includes('intact');

        // Custody, Ikramiya, Notes
        if (this.custodyInput) this.custodyInput.value = tx.custodyAmount ?? '0';
        if (this.ikramiyaInput) this.ikramiyaInput.value = tx.ikramiya ?? '0.00';
        if (this.notesInput) this.notesInput.value = tx.notes || '';

        // Attachments display
        this.displayExistingAttachment(this.wbPlaceholder, this.wbFilePreview, this.wbFileName, this.wbFileSize, tx.weighbridgeFileName, tx.weighbridgeFileSize);
        this.displayExistingAttachment(this.dsPlaceholder, this.dsFilePreview, this.dsFileName, this.dsFileSize, tx.dailySupplyFileName, tx.dailySupplyFileSize);
        this.displayExistingAttachment(this.bolPlaceholder, this.bolFilePreview, this.bolFileName, this.bolFileSize, tx.billOfLadingFileName, tx.billOfLadingFileSize);

        // Recalculate weights & shipping times
        this.recalculateAllWeights();
        this.recalculateShippingTime();

        // Change submit button text
        if (this.submitBtnText) this.submitBtnText.textContent = 'إعادة تقديم الطلب بعد التعديل (Resubmit Request)';

        // Show edit alert banner
        const reasonPart = tx.rejectionReason ? ` | سبب الرفض: "${this.escapeHtml(tx.rejectionReason)}"` : '';
        this.showAlert(`✏️ أنت الآن تقوم بتعديل الطلب المرفوض #${tx.transactionNumber} (أمر الشراء: ${tx.poNumber})${reasonPart}. قم بتصحيح البيانات المطلوبة ثم اضغط على "إعادة تقديم الطلب بعد التعديل".`, 'error');

        // Scroll to form
        if (this.stepForm) {
          this.stepForm.scrollIntoView({ behavior: 'smooth' });
        }
      } catch (err) {
        console.error('Failed to load transaction for edit:', err);
        this.showAlert('حدث خطأ أثناء تحميل بيانات الطلب للتعديل.', 'error');
      }
    }

    displayExistingAttachment(placeholderEl, previewEl, nameEl, sizeEl, fileName, fileSize) {
      if (fileName && previewEl && nameEl) {
        nameEl.textContent = `${fileName} (المرفق الحالي محفوظ)`;
        if (sizeEl) sizeEl.textContent = fileSize ? this.formatFileSize(fileSize) : '';
        if (placeholderEl) placeholderEl.style.display = 'none';
        previewEl.style.display = 'flex';
      }
    }

    resetFormKeepPo() {
      // Clear edit state
      this.editingTxId = null;
      this.editingTx = null;
      if (this.submitBtnText) this.submitBtnText.textContent = 'تسجيل واعتماد الحركة';

      // Clear file attachments
      this.wbAttachmentFile = null;
      this.dsAttachmentFile = null;
      this.bolAttachmentFile = null;

      [
        { input: this.wbAttachmentInput, placeholder: this.wbPlaceholder, preview: this.wbFilePreview, err: this.wbAttachmentError },
        { input: this.dsAttachmentInput, placeholder: this.dsPlaceholder, preview: this.dsFilePreview, err: this.dsAttachmentError },
        { input: this.bolAttachmentInput, placeholder: this.bolPlaceholder, preview: this.bolFilePreview, err: this.bolAttachmentError }
      ].forEach(item => {
        if (item.input) item.input.value = '';
        if (item.placeholder) item.placeholder.style.display = 'flex';
        if (item.preview) item.preview.style.display = 'none';
        if (item.err) {
          item.err.textContent = '';
          item.err.style.display = 'none';
        }
      });

      // Reset Destination Quantity back to Internal Weighbridge Net Weight
      this.destQtyUserEdited = false;
      if (!this.hasLockedInternalWb) {
        if (this.wbIntLoaded) this.wbIntLoaded.value = '';
        if (this.wbIntEmpty) this.wbIntEmpty.value = '';
        if (this.wbInternalCodeInput) this.wbInternalCodeInput.value = '';
      }
      if (this.wbDestQuantity) {
        const intNet = parseFloat(this.wbIntNet?.value);
        this.wbDestQuantity.value = (!isNaN(intNet) && intNet > 0) ? intNet.toFixed(3) : '';
      }

      // Clear manual Arrival Time and operational inputs
      if (this.arrivalInput) this.arrivalInput.value = '';
      if (this.driverPhoneInput) this.driverPhoneInput.value = '';
      if (this.carInput) this.carInput.value = '';
      if (this.driverSelect) this.driverSelect.selectedIndex = 0;
      this.syncDriverComboFromSelect();
      if (this.shippingRespInput) this.shippingRespInput.value = '';
      if (this.driverComboSearch) this.driverComboSearch.value = '';
      this.renderDriverComboList('');
      if (this.materialSelect) this.materialSelect.selectedIndex = 0;
      if (this.recNameInput) this.recNameInput.value = '';
      if (this.recTitleSelect) this.recTitleSelect.selectedIndex = 0;
      if (this.recDateInput) this.recDateInput.value = '';
      if (this.custodyInput) this.custodyInput.value = '';
      if (this.ikramiyaInput) this.ikramiyaInput.value = '0.00';
      if (this.notesInput) this.notesInput.value = '';

      if (this.statusSafeCheckbox) this.statusSafeCheckbox.checked = true;
      if (this.statusIntactCheckbox) this.statusIntactCheckbox.checked = true;

      this.recalculateAllWeights();
      this.recalculateShippingTime();
      this.clearAllFieldErrors();
      this.hideAlert();
    }

    setFieldError(inputEl, msg) {
      if (!inputEl) return;
      inputEl.classList.add('error');
      if (inputEl === this.driverSelect && this.driverComboTrigger) {
        this.driverComboTrigger.classList.add('error');
      }
      const group = inputEl.closest('.trans-form-group');
      if (group) {
        let errEl = group.querySelector('.trans-field-error');
        if (errEl) {
          errEl.textContent = msg;
          errEl.style.display = 'block';
        }
      }
    }

    clearAllFieldErrors() {
      document.querySelectorAll('.trans-input.error, .trans-select.error').forEach(el => el.classList.remove('error'));
      if (this.driverComboTrigger) {
        this.driverComboTrigger.classList.remove('error');
      }
      document.querySelectorAll('.trans-field-error').forEach(el => {
        el.textContent = '';
        el.style.display = 'none';
      });
      if (this.shippingTimeError) {
        this.shippingTimeError.style.display = 'none';
      }
      if (this.recStatusError) {
        this.recStatusError.style.display = 'none';
      }
      if (this.wbAttachmentError) this.wbAttachmentError.style.display = 'none';
      if (this.dsAttachmentError) this.dsAttachmentError.style.display = 'none';
      if (this.bolAttachmentError) this.bolAttachmentError.style.display = 'none';
    }

    showAlert(msg, type = 'success') {
      if (!this.alertBanner) return;
      this.alertBanner.className = `trans-alert-banner ${type}`;
      if (this.alertIcon) this.alertIcon.textContent = type === 'error' ? '⚠️' : '✓';
      if (this.alertTitle) this.alertTitle.textContent = type === 'error' ? 'تنبيه' : 'نجاح';
      if (this.alertDesc) this.alertDesc.textContent = msg;
      this.alertBanner.style.display = 'flex';
      this.alertBanner.scrollIntoView({ behavior: 'smooth' });
    }

    hideAlert() {
      if (this.alertBanner) this.alertBanner.style.display = 'none';
    }

    setSubmitLoading(isLoading) {
      this.isSubmitting = isLoading;
      if (this.submitBtn) this.submitBtn.disabled = isLoading;
      if (this.submitSpinner) this.submitSpinner.style.display = isLoading ? 'inline-block' : 'none';
      if (this.submitIcon) this.submitIcon.style.display = isLoading ? 'none' : 'inline-block';
      if (this.submitBtnText) this.submitBtnText.textContent = isLoading ? 'جاري الحفظ...' : 'حفظ';
    }

    escapeHtml(str) {
      if (!str) return '';
      return String(str)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#039;');
    }

    updateUserBadge(user) {
      if (!user) return;
      if (this.userNameEl) {
        this.userNameEl.textContent = user.fullName || user.username || 'مستخدم مصرح له';
      }
      if (this.userRoleEl) {
        let roleArabic = user.role || 'إدارة النقل';
        if (user.role === 'CEO') roleArabic = 'الرئيس التنفيذي';
        else if (user.role === 'IT') roleArabic = 'الدعم الفني / IT';
        else if (user.role === 'Transportation Manager' || user.role === 'TRANSPORTATION_MANAGER') roleArabic = 'مدير إدارة النقل';
        this.userRoleEl.textContent = roleArabic;
      }
      if (this.userAvatarEl) {
        const initials = (user.fullName || user.username || 'FS')
          .split(' ')
          .filter(Boolean)
          .map(w => w[0])
          .slice(0, 2)
          .join('')
          .toUpperCase();
        this.userAvatarEl.textContent = initials || 'FS';
      }
    }
  }

  // Create global instance
  window.TransportationApp = new TransportationManager();

  // Hook into ChatApp view transitions
  document.addEventListener('chat:view:changed', (e) => {
    if (e.detail && e.detail.view === 'transportation') {
      const user = window.ChatApi?.getCurrentUser();
      window.TransportationApp.updateUserBadge(user);
      window.TransportationApp.showPoEntryStep();
      window.TransportationApp.loadRecentTransactions();
    }
  });

})();
