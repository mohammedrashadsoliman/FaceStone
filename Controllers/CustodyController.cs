using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FaceStone.Web.Controllers;

[ApiController]
[Authorize(Policy = "ManagementAccess")]
[Route("api/management/custody")]
public class CustodyController : ControllerBase
{
    public const string SectionFactory = "FACTORY";
    public const string SectionCompanyPersonal = "COMPANY_PERSONAL";

    private static readonly HashSet<string> AllowedRanaUsernames = new(StringComparer.OrdinalIgnoreCase)
    {
        "rana",
        "rana.mgmt"
    };

    private static readonly HashSet<string> AllowedRanaEmails = new(StringComparer.OrdinalIgnoreCase)
    {
        "rana@facestone.com",
        "rana.mgmt@facestone.com"
    };

    private static readonly CultureInfo ArabicCulture = CultureInfo.GetCultureInfo("ar-EG");

    private readonly FaceStoneDbContext _db;

    public CustodyController(FaceStoneDbContext db)
    {
        _db = db;
    }

    private async Task<(UserAccount? User, IActionResult? ErrorResult)> VerifyRanaAuthorizedAsync()
    {
        var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdStr, out var userId))
        {
            return (null, Unauthorized(new { authorized = false, error = "غير مصرح بالوصول. يرجى تسجيل الدخول." }));
        }

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null || !user.IsActive || user.IsSuspended || !AppRoles.HasManagementAccess(user.Role))
        {
            return (null, StatusCode(StatusCodes.Status403Forbidden, new
            {
                authorized = false,
                error = "الحساب غير نشط أو لا يملك صلاحية الوصول."
            }));
        }

        var isRana = (!string.IsNullOrWhiteSpace(user.Username) && AllowedRanaUsernames.Contains(user.Username.Trim())) ||
                     (!string.IsNullOrWhiteSpace(user.Email) && AllowedRanaEmails.Contains(user.Email.Trim()));

        if (!isRana)
        {
            return (null, StatusCode(StatusCodes.Status403Forbidden, new
            {
                authorized = false,
                error = "عذراً، نظام العهدة متاح حصرياً لحساب الأستاذة رنا في الإدارة."
            }));
        }

        return (user, null);
    }

    private static string? NormalizeSectionType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Trim().ToUpperInvariant() switch
        {
            "FACTORY" => SectionFactory,
            "COMPANY_PERSONAL" => SectionCompanyPersonal,
            "COMPANY" => SectionCompanyPersonal,
            _ => null
        };
    }

    private static string? NormalizePaymentMethod(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Trim().ToLowerInvariant() switch
        {
            "instapay" or "insta pay" or "انستاباي" or "إنستاباي" => "InstaPay",
            "cash" or "نقدي" or "كاش" => "Cash",
            "vodafone cash" or "vodafonecash" or "فودافون كاش" => "Vodafone Cash",
            _ => null
        };
    }

    private static string PaymentMethodToArabic(string method) => method switch
    {
        "InstaPay" => "انستاباي",
        "Cash" => "نقدي",
        "Vodafone Cash" => "فودافون كاش",
        _ => method
    };

    private static string CollapseSpaces(string input) =>
        Regex.Replace((input ?? string.Empty).Trim(), @"\s+", " ");

    private static CustodyTransactionDto MapTransactionDto(CustodyTransaction t) => new()
    {
        Id = t.Id,
        CustodyAccountId = t.CustodyAccountId,
        SectionType = t.SectionType,
        TransactionDateTime = t.TransactionDateTime,
        DateKey = t.TransactionDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        RecipientNumber = t.RecipientNumber,
        Description = t.Description,
        Amount = t.Amount,
        Currency = "EGP",
        Beneficiary = t.Beneficiary,
        PaymentMethod = t.PaymentMethod,
        PaymentMethodAr = PaymentMethodToArabic(t.PaymentMethod),
        Notes = t.Notes,
        CreatedBy = t.CreatedBy,
        CreatedAt = t.CreatedAt,
        UpdatedBy = t.UpdatedBy,
        UpdatedAt = t.UpdatedAt
    };

    [HttpGet("access")]
    public async Task<IActionResult> VerifyAccess()
    {
        var (user, err) = await VerifyRanaAuthorizedAsync();
        if (err != null) return err;

        return Ok(new
        {
            authorized = true,
            username = user!.Username,
            fullName = user.FullName
        });
    }

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview()
    {
        var (_, err) = await VerifyRanaAuthorizedAsync();
        if (err != null) return err;

        var accounts = await _db.CustodyAccounts.AsNoTracking().ToListAsync();
        var txGroups = await _db.CustodyTransactions.AsNoTracking()
            .GroupBy(t => t.SectionType)
            .Select(g => new
            {
                SectionType = g.Key,
                Count = g.Count(),
                Total = g.Sum(x => x.Amount),
                Latest = g.Max(x => (DateTime?)x.TransactionDateTime)
            })
            .ToListAsync();

        CustodySectionSummaryDto BuildSection(string sectionType, string titleAr, string titleEn)
        {
            var stats = txGroups.FirstOrDefault(x => x.SectionType == sectionType);
            return new CustodySectionSummaryDto
            {
                SectionType = sectionType,
                TitleAr = titleAr,
                TitleEn = titleEn,
                AccountsCount = accounts.Count(a => a.SectionType == sectionType),
                TotalTransactions = stats?.Count ?? 0,
                TotalAmountSpent = stats?.Total ?? 0m,
                LatestTransactionAt = stats?.Latest
            };
        }

        var factory = BuildSection(SectionFactory, "عهدة المصنع", "Factory");
        var companyPersonal = BuildSection(SectionCompanyPersonal, "عهدة الشركة والمصروفات الشخصية", "Company & Personal Expenses");

        return Ok(new CustodyOverviewDto
        {
            Factory = factory,
            CompanyPersonal = companyPersonal,
            GrandTotalSpent = factory.TotalAmountSpent + companyPersonal.TotalAmountSpent,
            GrandTotalTransactions = factory.TotalTransactions + companyPersonal.TotalTransactions
        });
    }

    [HttpGet("accounts")]
    public async Task<IActionResult> GetAccounts([FromQuery] string? sectionType = null)
    {
        var (_, err) = await VerifyRanaAuthorizedAsync();
        if (err != null) return err;

        var query = _db.CustodyAccounts.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(sectionType))
        {
            var normalizedSection = NormalizeSectionType(sectionType);
            if (normalizedSection == null)
                return BadRequest(new { error = "نوع القسم المالي غير صالح." });
            query = query.Where(a => a.SectionType == normalizedSection);
        }

        var accounts = await query
            .OrderByDescending(a => a.IsSystemDefault)
            .ThenBy(a => a.Id)
            .ToListAsync();

        var accountIds = accounts.Select(a => a.Id).ToList();
        var allTxDatesAndAmounts = await _db.CustodyTransactions.AsNoTracking()
            .Where(t => accountIds.Contains(t.CustodyAccountId))
            .Select(t => new { t.CustodyAccountId, t.Amount, t.TransactionDateTime })
            .ToListAsync();

        var cards = accounts.Select(a =>
        {
            var txs = allTxDatesAndAmounts.Where(t => t.CustodyAccountId == a.Id).ToList();
            return new CustodyAccountCardDto
            {
                Id = a.Id,
                SectionType = a.SectionType,
                OwnerName = a.OwnerName,
                IsSystemDefault = a.IsSystemDefault,
                TotalTransactions = txs.Count,
                TotalAmountSpent = txs.Sum(x => x.Amount),
                LatestTransactionAt = txs.Count > 0 ? txs.Max(x => x.TransactionDateTime) : null,
                ActiveDaysCount = txs.Select(x => x.TransactionDateTime.Date).Distinct().Count()
            };
        }).ToList();

        return Ok(cards);
    }

    [HttpPost("accounts")]
    public async Task<IActionResult> CreateAccount([FromBody] CreateCustodyAccountDto dto)
    {
        var (user, err) = await VerifyRanaAuthorizedAsync();
        if (err != null) return err;

        var sectionType = NormalizeSectionType(dto?.SectionType);
        if (sectionType != SectionFactory)
        {
            return BadRequest(new
            {
                error = "إضافة موظف جديد متاحة فقط ضمن قسم عهدة المصنع."
            });
        }

        var cleanOwner = CollapseSpaces(dto!.OwnerName);
        if (string.IsNullOrWhiteSpace(cleanOwner))
        {
            return BadRequest(new { error = "يرجى إدخال اسم الموظف." });
        }

        var normalizedOwner = cleanOwner.ToLowerInvariant();
        var duplicateExists = await _db.CustodyAccounts
            .AnyAsync(a => a.SectionType == SectionFactory && a.NormalizedOwnerName == normalizedOwner);

        if (duplicateExists)
        {
            return Conflict(new { error = $"الموظف \"{cleanOwner}\" مسجل بالفعل في عهدة المصنع." });
        }

        var account = new CustodyAccount
        {
            SectionType = SectionFactory,
            OwnerName = cleanOwner,
            NormalizedOwnerName = normalizedOwner,
            IsSystemDefault = false,
            CreatedBy = user!.FullName,
            CreatedByUserId = user.Id,
            CreatedAt = DateTime.UtcNow
        };

        _db.CustodyAccounts.Add(account);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { error = $"الموظف \"{cleanOwner}\" مسجل بالفعل في عهدة المصنع." });
        }

        return CreatedAtAction(nameof(GetAccountSheet), new { id = account.Id }, new CustodyAccountCardDto
        {
            Id = account.Id,
            SectionType = account.SectionType,
            OwnerName = account.OwnerName,
            IsSystemDefault = account.IsSystemDefault,
            TotalTransactions = 0,
            TotalAmountSpent = 0m,
            LatestTransactionAt = null,
            ActiveDaysCount = 0
        });
    }

    [HttpGet("accounts/{id:int}/sheet")]
    public async Task<IActionResult> GetAccountSheet(
        int id,
        [FromQuery] string? date = null,
        [FromQuery] string? fromDate = null,
        [FromQuery] string? toDate = null,
        [FromQuery] string? paymentMethod = null,
        [FromQuery] string? search = null)
    {
        var (_, err) = await VerifyRanaAuthorizedAsync();
        if (err != null) return err;

        var account = await _db.CustodyAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (account == null)
        {
            return NotFound(new { error = "بطاقة العهدة غير موجودة." });
        }

        var allTransactions = await _db.CustodyTransactions.AsNoTracking()
            .Where(t => t.CustodyAccountId == account.Id && t.SectionType == account.SectionType)
            .OrderBy(t => t.TransactionDateTime)
            .ThenBy(t => t.Id)
            .ToListAsync();

        var availableDates = allTransactions
            .Select(t => t.TransactionDateTime.Date)
            .Distinct()
            .OrderByDescending(d => d)
            .Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .ToList();

        IEnumerable<CustodyTransaction> filtered = allTransactions;

        if (!string.IsNullOrWhiteSpace(date) &&
            DateTime.TryParseExact(date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var exactDate))
        {
            filtered = filtered.Where(t => t.TransactionDateTime.Date == exactDate.Date);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(fromDate) &&
                DateTime.TryParseExact(fromDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var startDate))
            {
                filtered = filtered.Where(t => t.TransactionDateTime.Date >= startDate.Date);
            }

            if (!string.IsNullOrWhiteSpace(toDate) &&
                DateTime.TryParseExact(toDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var endDate))
            {
                filtered = filtered.Where(t => t.TransactionDateTime.Date <= endDate.Date);
            }
        }

        if (!string.IsNullOrWhiteSpace(paymentMethod) && !paymentMethod.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedPm = NormalizePaymentMethod(paymentMethod);
            if (normalizedPm != null)
            {
                filtered = filtered.Where(t => t.PaymentMethod == normalizedPm);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim();
            filtered = filtered.Where(t =>
                (!string.IsNullOrEmpty(t.Description) && t.Description.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(t.Beneficiary) && t.Beneficiary.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(t.RecipientNumber) && t.RecipientNumber.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(t.Notes) && t.Notes.Contains(q, StringComparison.OrdinalIgnoreCase)));
        }

        var filteredList = filtered.ToList();

        var dailyTables = filteredList
            .GroupBy(t => t.TransactionDateTime.Date)
            .OrderByDescending(g => g.Key) // Newest daily table first
            .Select(g =>
            {
                var dayTx = g.OrderBy(t => t.TransactionDateTime).ThenBy(t => t.Id).ToList();
                return new CustodyDailyTableDto
                {
                    DateKey = g.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    DisplayDate = g.Key.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                    DayNameAr = g.Key.ToString("dddd", ArabicCulture),
                    TransactionsCount = dayTx.Count,
                    DailyTotal = dayTx.Sum(x => x.Amount),
                    Currency = "EGP",
                    Transactions = dayTx.Select(MapTransactionDto).ToList()
                };
            })
            .ToList();

        var overallTotal = allTransactions.Sum(x => x.Amount);
        var latestTx = allTransactions.Count > 0 ? allTransactions.Max(x => x.TransactionDateTime) : (DateTime?)null;

        return Ok(new CustodyAccountSheetDto
        {
            Account = new CustodyAccountCardDto
            {
                Id = account.Id,
                SectionType = account.SectionType,
                OwnerName = account.OwnerName,
                IsSystemDefault = account.IsSystemDefault,
                TotalTransactions = allTransactions.Count,
                TotalAmountSpent = overallTotal,
                LatestTransactionAt = latestTx,
                ActiveDaysCount = availableDates.Count
            },
            OverallTotalTransactions = allTransactions.Count,
            OverallTotalSpent = overallTotal,
            LatestTransactionDate = latestTx,
            AvailableDatesCount = availableDates.Count,
            AvailableDates = availableDates,
            FilteredTransactionsCount = filteredList.Count,
            FilteredTotalSpent = filteredList.Sum(x => x.Amount),
            DailyTables = dailyTables
        });
    }

    [HttpPost("accounts/{id:int}/transactions")]
    public async Task<IActionResult> CreateTransaction(int id, [FromBody] SaveCustodyTransactionDto dto)
    {
        var (user, err) = await VerifyRanaAuthorizedAsync();
        if (err != null) return err;

        var account = await _db.CustodyAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (account == null)
        {
            return NotFound(new { error = "بطاقة العهدة غير موجودة." });
        }

        if (dto == null)
        {
            return BadRequest(new { error = "بيانات الحركة مطلوبة." });
        }

        var clientRequestId = string.IsNullOrWhiteSpace(dto.ClientRequestId) ? null : dto.ClientRequestId.Trim();
        if (clientRequestId != null)
        {
            var existing = await _db.CustodyTransactions.AsNoTracking()
                .FirstOrDefaultAsync(t => t.ClientRequestId == clientRequestId);
            if (existing != null)
            {
                return Ok(MapTransactionDto(existing));
            }
        }

        var validationError = ValidateTransactionPayload(dto, out var normalizedMethod, out var normalizedAmount);
        if (validationError != null)
        {
            return BadRequest(new { error = validationError });
        }

        var tx = new CustodyTransaction
        {
            CustodyAccountId = account.Id,
            SectionType = account.SectionType,
            TransactionDateTime = dto.TransactionDateTime,
            RecipientNumber = string.IsNullOrWhiteSpace(dto.RecipientNumber) ? null : dto.RecipientNumber.Trim(),
            Description = dto.Description.Trim(),
            Amount = normalizedAmount,
            Currency = "EGP",
            Beneficiary = dto.Beneficiary.Trim(),
            PaymentMethod = normalizedMethod!,
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            ClientRequestId = clientRequestId,
            CreatedBy = user!.FullName,
            CreatedByUserId = user.Id,
            CreatedAt = DateTime.UtcNow
        };

        _db.CustodyTransactions.Add(tx);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException) when (clientRequestId != null)
        {
            var concurrentExisting = await _db.CustodyTransactions.AsNoTracking()
                .FirstOrDefaultAsync(t => t.ClientRequestId == clientRequestId);
            if (concurrentExisting != null)
            {
                return Ok(MapTransactionDto(concurrentExisting));
            }
            throw;
        }

        return CreatedAtAction(nameof(GetAccountSheet), new { id = account.Id }, MapTransactionDto(tx));
    }

    [HttpPut("transactions/{txId:int}")]
    public async Task<IActionResult> UpdateTransaction(int txId, [FromBody] SaveCustodyTransactionDto dto)
    {
        var (user, err) = await VerifyRanaAuthorizedAsync();
        if (err != null) return err;

        var tx = await _db.CustodyTransactions.FirstOrDefaultAsync(t => t.Id == txId);
        if (tx == null)
        {
            return NotFound(new { error = "الحركة المالية غير موجودة." });
        }

        if (dto == null)
        {
            return BadRequest(new { error = "بيانات الحركة مطلوبة." });
        }

        var validationError = ValidateTransactionPayload(dto, out var normalizedMethod, out var normalizedAmount);
        if (validationError != null)
        {
            return BadRequest(new { error = validationError });
        }

        tx.TransactionDateTime = dto.TransactionDateTime;
        tx.RecipientNumber = string.IsNullOrWhiteSpace(dto.RecipientNumber) ? null : dto.RecipientNumber.Trim();
        tx.Description = dto.Description.Trim();
        tx.Amount = normalizedAmount;
        tx.Currency = "EGP";
        tx.Beneficiary = dto.Beneficiary.Trim();
        tx.PaymentMethod = normalizedMethod!;
        tx.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
        tx.UpdatedBy = user!.FullName;
        tx.UpdatedByUserId = user.Id;
        tx.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(MapTransactionDto(tx));
    }

    [HttpDelete("transactions/{txId:int}")]
    public async Task<IActionResult> DeleteTransaction(int txId)
    {
        var (_, err) = await VerifyRanaAuthorizedAsync();
        if (err != null) return err;

        var tx = await _db.CustodyTransactions.FirstOrDefaultAsync(t => t.Id == txId);
        if (tx == null)
        {
            return NotFound(new { error = "الحركة المالية غير موجودة." });
        }

        var accountId = tx.CustodyAccountId;
        _db.CustodyTransactions.Remove(tx);
        await _db.SaveChangesAsync();

        return Ok(new { deleted = true, id = txId, custodyAccountId = accountId });
    }

    private static string? ValidateTransactionPayload(SaveCustodyTransactionDto dto, out string? normalizedMethod, out decimal normalizedAmount)
    {
        normalizedMethod = NormalizePaymentMethod(dto.PaymentMethod);
        normalizedAmount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero);

        if (dto.TransactionDateTime == default)
            return "تاريخ ووقت الحركة مطلوب.";
        if (normalizedAmount <= 0m)
            return "يجب أن يكون المبلغ أكبر من صفر.";
        if (string.IsNullOrWhiteSpace(dto.Description))
            return "البيان / وصف الحركة مطلوب.";
        if (string.IsNullOrWhiteSpace(dto.Beneficiary))
            return "اسم الجهة / المستفيد مطلوب.";
        if (normalizedMethod == null)
            return "طريقة الدفع يجب أن تكون: انستاباي أو نقدي أو فودافون كاش.";

        return null;
    }
}
