using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManager.API.Controllers;
using TaskManager.API.Data;
using TaskManager.API.Models;
using TaskManager.API.DTOs;

namespace TaskManager.API.Tests.Dashboard;

public class DashboardControllerTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new AppDbContext(options);
    }

    private static DashboardController CreateController(
        AppDbContext context,
        string userId,
        bool isAdmin = false)
    {
        var controller = new DashboardController(context);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId)
        };

        if (isAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "Admin"));

        var identity = new ClaimsIdentity(
            claims,
            "TestAuthentication");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            }
        };

        return controller;
    }

    private static async Task AddUsers(AppDbContext context)
    {
        context.Users.AddRange(
            new ApplicationUser
            {
                Id = "user-1",
                UserName = "user1",
                Email = "user1@test.com"
            },
            new ApplicationUser
            {
                Id = "user-2",
                UserName = "user2",
                Email = "user2@test.com"
            },
            new ApplicationUser
            {
                Id = "user-3",
                UserName = "user3",
                Email = "user3@test.com"
            });

        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task GetSummary_EmptyDatabase_ReturnsZeroCounts()
    {
        using var context = CreateContext();

        var controller = CreateController(context, "user-1");

        var result = await controller.GetSummary(
            CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);

        var summary = Assert.IsType<DashboardSummaryDto>(
            okResult.Value);

        Assert.Equal(0, summary.TotalTasks);
        Assert.Equal(0, summary.PendingTasks);
        Assert.Equal(0, summary.CompletedTasks);
    }

    [Fact]
    public async Task GetSummary_Admin_ReturnsAllActiveTasks()
    {
        using var context = CreateContext();

        await AddUsers(context);

        context.Tasks.AddRange(
            new TaskItem
            {
                Title = "Task 1",
                CreatedByUserId = "user-1",
                AssignedToUserId = "user-1"
            },
            new TaskItem
            {
                Title = "Task 2",
                CreatedByUserId = "user-2",
                AssignedToUserId = "user-3"
            },
            new TaskItem
            {
                Title = "Deleted Task",
                CreatedByUserId = "user-1",
                AssignedToUserId = "user-1",
                IsDeleted = true
            });

        await context.SaveChangesAsync();

        var controller = CreateController(
            context,
            "admin-1",
            isAdmin: true);

        var result = await controller.GetSummary(
            CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);

        var summary = Assert.IsType<DashboardSummaryDto>(
            okResult.Value);

        Assert.Equal(2, summary.TotalTasks);
    }

    [Fact]
    public async Task GetSummary_User_ReturnsOnlyVisibleTasks()
    {
        using var context = CreateContext();

        await AddUsers(context);

        context.Tasks.AddRange(
            new TaskItem
            {
                Title = "Created Task",
                CreatedByUserId = "user-1",
                AssignedToUserId = "user-2"
            },
            new TaskItem
            {
                Title = "Assigned Task",
                CreatedByUserId = "user-2",
                AssignedToUserId = "user-1"
            },
            new TaskItem
            {
                Title = "Other User Task",
                CreatedByUserId = "user-2",
                AssignedToUserId = "user-3"
            });

        await context.SaveChangesAsync();

        var controller = CreateController(context, "user-1");

        var result = await controller.GetSummary(
            CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);

        var summary = Assert.IsType<DashboardSummaryDto>(
            okResult.Value);

        Assert.Equal(2, summary.TotalTasks);
    }

    [Fact]
    public async Task GetSummary_ReturnsCorrectTaskStatistics()
    {
        using var context = CreateContext();

        await AddUsers(context);

        var today = DateTime.UtcNow.Date;

        context.Tasks.AddRange(
            new TaskItem
            {
                Title = "Overdue Task",
                CreatedByUserId = "user-1",
                AssignedToUserId = "user-1",
                Status = TaskItemStatus.Pending,
                Priority = TaskPriority.High,
                DueDate = today.AddDays(-1)
            },
            new TaskItem
            {
                Title = "Today's Task",
                CreatedByUserId = "user-1",
                AssignedToUserId = "user-1",
                Status = TaskItemStatus.InProgress,
                DueDate = today
            },
            new TaskItem
            {
                Title = "Completed Task",
                CreatedByUserId = "user-1",
                AssignedToUserId = "user-1",
                Status = TaskItemStatus.Completed,
                DueDate = today.AddDays(-2)
            });

        await context.SaveChangesAsync();

        var controller = CreateController(context, "user-1");

        var result = await controller.GetSummary(
            CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);

        var summary = Assert.IsType<DashboardSummaryDto>(
            okResult.Value);

        Assert.Equal(3, summary.TotalTasks);
        Assert.Equal(1, summary.PendingTasks);
        Assert.Equal(1, summary.InProgressTasks);
        Assert.Equal(1, summary.CompletedTasks);
        Assert.Equal(1, summary.OverdueTasks);
        Assert.Equal(1, summary.DueTodayTasks);
        Assert.Equal(1, summary.HighPriorityTasks);
    }
}