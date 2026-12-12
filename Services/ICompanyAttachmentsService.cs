using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Services;

public interface ICompanyAttachmentsService
{
    Task<CompanyAttachmentListResponseDto> GetAttachmentsAsync(
        CompanyAttachmentFilterDto filter,
        CancellationToken ct = default);

    Task<ResolvedCompanyAttachmentFile?> ResolveAttachmentAsync(
        string key,
        CancellationToken ct = default);
}
