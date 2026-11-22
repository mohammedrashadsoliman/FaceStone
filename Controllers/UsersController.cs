using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FaceStone.Web.Data;
using FaceStone.Web.Models;
using FaceStone.Web.Models.DTOs;
using FaceStone.Web.Services;

namespace FaceStone.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Accountant,CEO,IT")]
[Produces("application/json")]
public class UsersController : ControllerBase
{
    private readonly FaceStoneDbContext _context;
    private readonly IAuthService _authService;

    public UsersController(FaceStoneDbContext context, IAuthService authService)
    {
        _context = context;
        _authService = authService;
    }

    /// <summary>
    /// Retrieve list of all users, with optional filtering by role or search term.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<UserDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers([FromQuery] string? role, [FromQuery] string? search)
    {
        var query = _context.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(role))
        {
            query = query.Where(u => u.Role == role);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(s) ||
                u.Username.ToLower().Contains(s) ||
                u.Email.ToLower().Contains(s) ||
                u.PhoneNumber.Contains(s));
        }

        var users = await query
            .OrderBy(u => u.FullName)
            .ToListAsync();

        var dtos = users.Select(u => _authService.MapToUserDto(u)).ToList();
        return Ok(ApiResponse<List<UserDto>>.Ok(dtos));
    }

    /// <summary>
    /// Retrieve single user details by ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserById(Guid id)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("User not found."));
        }

        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user)));
    }

    /// <summary>
    /// Create a new user account (including Coordinator role).
    /// Authorized for administrators (CEO, IT).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "CEO,IT")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserAccountDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password))
        {
            return BadRequest(ApiResponse.Fail("بيانات المستخدم غير مكتملة."));
        }

        var usernameExists = await _context.Users.AnyAsync(u => u.Username == dto.Username.Trim());
        if (usernameExists)
        {
            return BadRequest(ApiResponse.Fail("اسم المستخدم مستخدم بالفعل."));
        }

        var emailExists = await _context.Users.AnyAsync(u => u.Email == dto.Email.Trim());
        if (emailExists)
        {
            return BadRequest(ApiResponse.Fail("البريد الإلكتروني مسجل بالفعل."));
        }

        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            FullName = dto.FullName.Trim(),
            Username = dto.Username.Trim(),
            Email = dto.Email.Trim(),
            CountryCode = string.IsNullOrWhiteSpace(dto.CountryCode) ? "+20" : dto.CountryCode.Trim(),
            PhoneNumber = dto.PhoneNumber.Trim(),
            Role = string.IsNullOrWhiteSpace(dto.Role) ? AppRoles.Employee : dto.Role.Trim(),
            PasswordHash = _authService.HashPassword(dto.Password),
            CreatedAt = DateTime.UtcNow
        };

        await _context.Users.AddAsync(user);
        await _context.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user), "تم إنشاء الحساب بنجاح."));
    }

    /// <summary>
    /// Assign or change a user's role (e.g. assign Coordinator role).
    /// Authorized for administrators (CEO, IT).
    /// </summary>
    [HttpPut("{id:guid}/role")]
    [Authorize(Roles = "CEO,IT")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignRole(Guid id, [FromBody] AssignRoleDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Role))
        {
            return BadRequest(ApiResponse.Fail("يرجى تحديد الصلاحية المطلوبة."));
        }

        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponse.Fail("المستخدم غير موجود."));
        }

        user.Role = dto.Role.Trim();
        await _context.SaveChangesAsync();

        return Ok(ApiResponse<UserDto>.Ok(_authService.MapToUserDto(user), "تم تحديث الصلاحية بنجاح."));
    }
}
