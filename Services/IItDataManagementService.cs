using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;

namespace FaceStone.Web.Services;

public interface IItDataManagementService
{
    Task<ItClearDataPreviewDto> GetClearAllPreviewAsync(CancellationToken ct = default);

    Task<(bool Success, string? ErrorMessage, ItClearDataResultDto? Result)> ClearAllOperationalDataAsync(
        ItClearDataRequestDto request,
        UserAccount actor,
        string? ipAddress,
        CancellationToken ct = default);

    List<ItClearDataBackupFileDto> ListBackups();

    (string DiskPath, string FileName)? ResolveBackupFile(string fileName);

    Task<ItDeleteTransactionPreviewDto?> PreviewDeleteTransactionAsync(string key, CancellationToken ct = default);

    Task<(bool Success, int StatusCode, string? ErrorMessage, ItDeleteTransactionResultDto? Result)> DeleteTransactionAsync(
        string key,
        ItDeleteTransactionRequestDto request,
        UserAccount actor,
        string? ipAddress,
        CancellationToken ct = default);
}
