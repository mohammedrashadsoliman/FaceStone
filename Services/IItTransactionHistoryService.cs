using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Services;

public interface IItTransactionHistoryService
{
    Task<ItTransactionListResponseDto> GetTransactionsAsync(
        ItTransactionFilterDto filter,
        CancellationToken ct = default);

    Task<ItTransactionDetailDto?> GetTransactionDetailAsync(
        string key,
        CancellationToken ct = default);

    Task<ResolvedItTransactionAttachmentFile?> ResolveAttachmentAsync(
        string attachmentKey,
        CancellationToken ct = default);
}
