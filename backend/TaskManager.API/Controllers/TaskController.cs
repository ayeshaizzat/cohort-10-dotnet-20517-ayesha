using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManager.API.Data;
using TaskManager.API.DTOs;
using TaskManager.API.Models;

namespace TaskManager.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TasksController : ControllerBase
{
    private readonly AppDbContext _context;
private readonly ILogger<TasksController> _logger;

public TasksController(AppDbContext context, ILogger<TasksController> logger)
{
    _context = context;
    _logger = logger;
}

    private string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private IQueryable<TaskItem> VisibleTasks() =>
        _context.Tasks.Where(t =>
            User.IsInRole("Admin") ||
            t.CreatedByUserId == CurrentUserId ||
            t.AssignedToUserId == CurrentUserId);

    private static TaskResponseDto ToResponse(TaskItem t) => new()
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        Status = t.Status,
        Priority = t.Priority,
        DueDate = t.DueDate,
        CategoryId = t.CategoryId,
        AssignedToId = t.AssignedToUserId,
        CreatedById = t.CreatedByUserId,
        RowVersion = t.RowVersion
    };

    
        [HttpPost]
    public async Task<IActionResult> Create(CreateTaskDto dto)
    {
        await using var transaction = _context.Database.IsRelational() ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable) : null;

        var assignedToId = dto.AssignedToId ?? CurrentUserId;

        var userExists = await _context.Users.AnyAsync(u =>
            u.Id == assignedToId && !u.IsDeleted);

        if (!userExists)
            return BadRequest("Assigned user does not exist or is inactive.");

        if (dto.CategoryId.HasValue)
        {
           var category = await _context.Categories
    .FromSqlInterpolated(
        $"SELECT * FROM [Categories] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {dto.CategoryId.Value}")
     .FirstOrDefaultAsync();

     if (category is null)
     return BadRequest("Category does not exist or is deleted.");
        }

        var task = new TaskItem
        {
            Title = dto.Title,
            Description = dto.Description ?? string.Empty,
            Priority = dto.Priority,
            DueDate = dto.DueDate!.Value,
            CategoryId = dto.CategoryId,
            AssignedToUserId = assignedToId,
            CreatedByUserId = CurrentUserId
        };

        _context.Tasks.Add(task);

        await _context.SaveChangesAsync();
        if (transaction != null) await transaction.CommitAsync();
        _logger.LogInformation("Task {TaskId} created by {UserId}", task.Id, CurrentUserId);
        return StatusCode(201, ToResponse(task));
    }
    
    [HttpGet]
    public async Task<IActionResult> GetAll(
    [FromQuery] TaskItemStatus? status,
    [FromQuery] TaskPriority? priority,
    [FromQuery] int? categoryId)
{
    var query = VisibleTasks();

    if (status.HasValue)
        query = query.Where(t => t.Status == status.Value);

    if (priority.HasValue)
        query = query.Where(t => t.Priority == priority.Value);

    if (categoryId.HasValue)
        query = query.Where(t => t.CategoryId == categoryId.Value);

    var tasks = await query.ToListAsync();

    return Ok(tasks.Select(ToResponse));
}

    
       [HttpPut("{id}")]
public async Task<IActionResult> Update(int id, UpdateTaskDto dto)
{
    await using var transaction = _context.Database.IsRelational()
        ? await _context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable)
        : null;

   
    if (dto.CategoryId.HasValue)
    {
        var category = await _context.Categories
            .FromSqlInterpolated(
                $"SELECT * FROM [Categories] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {dto.CategoryId.Value}")
            .FirstOrDefaultAsync();

        if (category is null)
            return BadRequest("Category does not exist or is deleted.");
    }

    
    var task = await VisibleTasks()
        .FirstOrDefaultAsync(t => t.Id == id);

    if (task == null)
        return NotFound();

    
    var isReassigning = dto.AssignedToId != null &&
        dto.AssignedToId != task.AssignedToUserId;

    if (isReassigning &&
        !User.IsInRole("Admin") &&
        task.CreatedByUserId != CurrentUserId)
    {
        return Forbid();
    }

    
    if (dto.AssignedToId != null)
    {
        var userExists = await _context.Users.AnyAsync(u =>
            u.Id == dto.AssignedToId && !u.IsDeleted);

        if (!userExists)
            return BadRequest("Assigned user does not exist or is inactive.");
    }

    
    task.Title = dto.Title;
    task.Description = dto.Description ?? string.Empty;
    task.Status = dto.Status;
    task.Priority = dto.Priority;
    task.DueDate = dto.DueDate!.Value;
    task.CategoryId = dto.CategoryId;

    if (dto.AssignedToId != null)
        task.AssignedToUserId = dto.AssignedToId;

    task.UpdatedAt = DateTime.UtcNow;

    _context.Entry(task)
        .Property(t => t.RowVersion)
        .OriginalValue = dto.RowVersion!;

    
    try
    {
        await _context.SaveChangesAsync();

        if (transaction != null)
            await transaction.CommitAsync();
    }
    catch (DbUpdateConcurrencyException)
    {
        return Conflict(new
        {
            message = "Task was changed by someone else. Reload and try again."
        });
    }
    _logger.LogInformation("Task {TaskId} updated by {UserId}", task.Id, CurrentUserId);
    return Ok(ToResponse(task));
}

    
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var task = await VisibleTasks()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task == null)
            return NotFound();

        if (!User.IsInRole("Admin") &&
            task.CreatedByUserId != CurrentUserId)
        {
            return Forbid();
        }

        task.IsDeleted = true;
        task.UpdatedAt = DateTime.UtcNow;

         try
{
    await _context.SaveChangesAsync();
}
catch (DbUpdateConcurrencyException)
{
    return Conflict(new { message = "Task was changed by someone else. Reload and try again." });
}
_logger.LogInformation("Task {TaskId} deleted by {UserId}", task.Id, CurrentUserId);
return NoContent();
    }
}