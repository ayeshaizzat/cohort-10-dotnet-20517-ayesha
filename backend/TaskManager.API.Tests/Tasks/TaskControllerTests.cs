using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskManager.API.Controllers;
using TaskManager.API.Data;
using TaskManager.API.DTOs;
using TaskManager.API.Models;

namespace TaskManager.API.Tests.Tasks;

public class TaskControllerTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static TasksController CreateController(AppDbContext context, string userId) =>
        new(context, NullLogger<TasksController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "Test"))
                }
            }
        };

    private static async Task<TaskItem> AddTask(AppDbContext context)
    {
        var task = new TaskItem
        {
            Title = "Test",
            DueDate = DateTime.UtcNow,
            CreatedByUserId = "owner",
            AssignedToUserId = "helper"
        };
        context.Tasks.Add(task);
        await context.SaveChangesAsync();
        return task;
    }

    [Fact]
    public async Task Create_WithoutAssignee_AssignsToCurrentUser()
    {
        using var context = CreateContext();
        context.Users.Add(new ApplicationUser { Id = "owner" });
        await context.SaveChangesAsync();

        var result = await CreateController(context, "owner")
            .Create(new CreateTaskDto { Title = "New", DueDate = DateTime.UtcNow });

        Assert.Equal(201, Assert.IsType<ObjectResult>(result).StatusCode);
        Assert.Equal("owner", context.Tasks.Single().AssignedToUserId);
    }

    [Fact]
    public async Task Delete_ByOwner_SoftDeletes()
    {
        using var context = CreateContext();
        var task = await AddTask(context);

        var result = await CreateController(context, "owner").Delete(task.Id);

        Assert.IsType<NoContentResult>(result);
        Assert.True(context.Tasks.IgnoreQueryFilters().Single().IsDeleted);
    }

    [Fact]
    public async Task Delete_ByAssignee_ReturnsForbid()
    {
        using var context = CreateContext();
        var task = await AddTask(context);

        var result = await CreateController(context, "helper").Delete(task.Id);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Delete_ByStranger_ReturnsNotFound()
    {
        using var context = CreateContext();
        var task = await AddTask(context);

        var result = await CreateController(context, "stranger").Delete(task.Id);

        Assert.IsType<NotFoundResult>(result);
    }
}