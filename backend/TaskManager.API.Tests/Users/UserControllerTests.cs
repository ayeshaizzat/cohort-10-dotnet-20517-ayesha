using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManager.API.Controllers;
using TaskManager.API.Data;
using TaskManager.API.Models;

namespace TaskManager.API.Tests.Users;

public class UsersControllerTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task GetAll_ExcludesDeletedUsers()
    {
        using var context = CreateContext();
        context.Users.AddRange(
            new ApplicationUser { Id = "1", FullName = "Active" },
            new ApplicationUser { Id = "2", FullName = "Gone", IsDeleted = true });
        await context.SaveChangesAsync();

        var result = await new UsersController(context).GetAll();

        var ok = Assert.IsType<OkObjectResult>(result);
        var users = Assert.IsAssignableFrom<IEnumerable<object>>(ok.Value);
        var user = Assert.Single(users);
        Assert.Equal("1", user.GetType().GetProperty("Id")!.GetValue(user));
    }
}