namespace FaceStone.Web.Models;

public class Transportation
{
    public int Id { get; set; }

    public int TransactionNumber { get; set; }

    public DateTime TransactionDate { get; set; }

    public string CarNumber { get; set; } = string.Empty;

    public string DriverName { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string PONumber { get; set; } = string.Empty;

    public string MaterialType { get; set; } = string.Empty;

    public decimal WeightBeforeLoading { get; set; }

    public decimal WeightWhenEnteringFactory { get; set; }

    public decimal WeightWhenExitingFactory { get; set; }

    public decimal ExpectedWeight { get; set; }

    public decimal NetWeight { get; set; }

    /// <summary>
    /// اسم الشركة - Company name retrieved automatically from PO
    /// </summary>
    public string CompanyName { get; set; } = string.Empty;

    /// <summary>
    /// الوزن الداخلي = الوزن الداخلي قائم - الوزن الداخلي فارغ
    /// </summary>
    public decimal InternalWeight { get; set; }

    /// <summary>
    /// الوزن الخارجي قائم - External loaded weighbridge measurement
    /// </summary>
    public decimal ExternalLoadedWeight { get; set; }

    /// <summary>
    /// الوزن الخارجي فارغ - External empty weighbridge measurement
    /// </summary>
    public decimal ExternalEmptyWeight { get; set; }

    /// <summary>
    /// الوزن الخارجي = الوزن الخارجي قائم - الوزن الخارجي فارغ
    /// </summary>
    public decimal ExternalNetWeight { get; set; }

    /// <summary>
    /// كمية هالك = ABS(الوزن الداخلي - الوزن الخارجي)
    /// </summary>
    public decimal WasteQuantity { get; set; }

    /// <summary>
    /// رقم هاتف السائق - Optional driver contact number
    /// </summary>
    public string? DriverPhone { get; set; }

    /// <summary>
    /// تاريخ المغادرة - Date and time truck left factory
    /// </summary>
    public DateTime? DepartureTime { get; set; }

    /// <summary>
    /// تاريخ الوصول - Date and time truck arrived at destination
    /// </summary>
    public DateTime? ArrivalTime { get; set; }

    /// <summary>
    /// مسؤول شركة الشحن (مالك/مسؤول شركة الشحن المشغلة للسائق المختار)
    /// Shipping Responsible - Courier company owner / responsible person
    /// </summary>
    public string? ShippingResponsible { get; set; }

    /// <summary>
    /// المسؤول عن الشحن - Fixed enum option: محمد ناجح
    /// </summary>
    public string ShippingSupervisor { get; set; } = "محمد ناجح";

    /// <summary>
    /// مسؤول القسم - Fixed enum option: ازهر محمد
    /// </summary>
    public string DepartmentSupervisor { get; set; } = "ازهر محمد";

    /// <summary>
    /// اسم مستلم الشحنة - Free-text recipient name
    /// </summary>
    public string? RecipientName { get; set; }

    /// <summary>
    /// مسمى مستلم الشحنة - Controlled enum recipient title
    /// </summary>
    public string? RecipientTitle { get; set; }

    /// <summary>
    /// تاريخ الاستلام - Shipment receipt date and time
    /// </summary>
    public DateTime? ReceivedDate { get; set; }

    /// <summary>
    /// كود المرجع للميزان الداخلي - Unique auto-generated internal weighbridge code
    /// </summary>
    public string? InternalWeighbridgeCode { get; set; }

    /// <summary>
    /// تاريخ ووقت الوزن الفارغ للميزان الداخلي
    /// </summary>
    public DateTime? InternalEmptyWeightTime { get; set; }

    /// <summary>
    /// تاريخ ووقت الوزن القائم للميزان الداخلي (بداية وقت الشحن)
    /// </summary>
    public DateTime? InternalLoadedWeightTime { get; set; }

    /// <summary>
    /// كود المرجع للميزان الخارجي - Unique auto-generated external weighbridge code
    /// </summary>
    public string? ExternalWeighbridgeCode { get; set; }

    /// <summary>
    /// تاريخ ووقت الوزن الفارغ للميزان الخارجي
    /// </summary>
    public DateTime? ExternalEmptyWeightTime { get; set; }

    /// <summary>
    /// تاريخ ووقت الوزن القائم للميزان الخارجي (نهاية وقت الشحن)
    /// </summary>
    public DateTime? ExternalLoadedWeightTime { get; set; }

    /// <summary>
    /// مدة الشحن المحسوبة بالدقائق = تاريخ ووقت الوزن القائم الخارجي - تاريخ ووقت الوزن القائم الداخلي
    /// </summary>
    public int? ShippingDurationMinutes { get; set; }

    public string Destination { get; set; } = string.Empty;

    public string TransactionStatus { get; set; } = string.Empty;

    public string ReceivingStatus { get; set; } = string.Empty;

    public string? Notes { get; set; }
 
    /// <summary>
    /// الرقم المرجعي التتبعي للإنتاج المشترك الصادر من قسم المعمل
    /// </summary>
    public int? ProductionReferenceNumber { get; set; }
 
    /// <summary>
    /// اكرامية - Tip/Gratuity field collected for Transportation transactions (decimal)
    /// </summary>
    public decimal Ikramiya { get; set; }

    /// <summary>
    /// العهدة - Custody / Petty Cash amount collected for Transportation transactions (decimal, required)
    /// </summary>
    public decimal CustodyAmount { get; set; }

    /// <summary>
    /// Path to mandatory invoice document (PDF/JPG) stored in uploads/transportation
    /// </summary>
    public string? InvoiceAttachmentPath { get; set; }

    public string? InvoiceFileName { get; set; }

    public string? InvoiceFileType { get; set; }

    public long InvoiceFileSize { get; set; }

    /// <summary>
    /// مرفق الميزان - Weighbridge section mandatory attachment (PDF/JPG)
    /// </summary>
    public string? WeighbridgeAttachmentPath { get; set; }

    public string? WeighbridgeFileName { get; set; }

    public string? WeighbridgeFileType { get; set; }

    public long WeighbridgeFileSize { get; set; }

    /// <summary>
    /// مرفق يومية التوريد - Daily Supply section mandatory attachment (PDF/JPG)
    /// </summary>
    public string? DailySupplyAttachmentPath { get; set; }

    public string? DailySupplyFileName { get; set; }

    public string? DailySupplyFileType { get; set; }

    public long DailySupplyFileSize { get; set; }

    /// <summary>
    /// مرفق بوليصة الشحن - Bill of Lading section mandatory attachment (PDF/JPG)
    /// </summary>
    public string? BillOfLadingAttachmentPath { get; set; }

    public string? BillOfLadingFileName { get; set; }

    public string? BillOfLadingFileType { get; set; }

    public long BillOfLadingFileSize { get; set; }

    public string? SubmittedBy { get; set; }

    public Guid? SubmittedByUserId { get; set; }

    public int? PurchaseOrderId { get; set; }

    public PurchaseOrder? PurchaseOrder { get; set; }

    /// <summary>
    /// إذن صرف المستودع المرتبط - المصدر الفعلي لحركة النقل والشحن
    /// </summary>
    public int? StorageOperationId { get; set; }
    public StorageOperation? StorageOperation { get; set; }

    /// <summary>
    /// بند إذن الصرف المحدد (عند الصرف متعدد الأصناف أو التشغيلات)
    /// </summary>
    public int? StorageOperationItemId { get; set; }
    public StorageOperationItem? StorageOperationItem { get; set; }

    /// <summary>
    /// رقم إذن الصرف (e.g. EXP-2026-0001 أو #1)
    /// </summary>
    public string? ExportTransactionNumber { get; set; }

    /// <summary>
    /// نوع الصرف: RAW_MATERIAL (مواد خام) | FINISHED_PRODUCT (منتج نهائي)
    /// </summary>
    public string? ExportType { get; set; }

    /// <summary>
    /// أمر الإنتاج المرتبط (عند نقل منتج نهائي)
    /// </summary>
    public int? ProductionOrderId { get; set; }
    public ProductionOrder? ProductionOrder { get; set; }

    /// <summary>
    /// عملية الإنتاج المرتبطة
    /// </summary>
    public int? ProductionProcessId { get; set; }
    public ProductionProcess? ProductionProcess { get; set; }

    /// <summary>
    /// رقم التصنيع للمنتج النهائي
    /// </summary>
    public string? ManufactureNumber { get; set; }

    /// <summary>
    /// رقم التشغيلة / الدفعة المصروفة
    /// </summary>
    public string? BatchNumber { get; set; }

    /// <summary>
    /// كود العينة / المرجع المعملي
    /// </summary>
    public string? SampleCode { get; set; }

    /// <summary>
    /// مستودع المصدر المحمل منه
    /// </summary>
    public int? SourceStorageLocationId { get; set; }
    public string? SourceStorageLocationName { get; set; }

    /// <summary>
    /// كود المشروع (اختياري) - Optional Project Code relationship
    /// </summary>
    public int? ProjectCodeId { get; set; }
    public ProjectCode? ProjectCode { get; set; }

    /// <summary>
    /// القيمة النصية لكود المشروع (e.g. PRJ-NAC-R3) لتسريع الاستعلام والعرض
    /// </summary>
    public string? ProjectCodeValue { get; set; }

    public DateTime DateOfSubmit { get; set; }

    /// <summary>
    /// حالة المراجعة والاعتماد لقسم التحكم والمراقبة: PENDING | APPROVED | REJECTED
    /// </summary>
    public string ApprovalStatus { get; set; } = "PENDING";

    public string? ReviewedBy { get; set; }

    public Guid? ReviewedByUserId { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public string? RejectionReason { get; set; }
}
