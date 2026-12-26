using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using TaskManager.API.Controllers;
using TaskManager.API.DTOs;
using TaskManager.API.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace TaskManager.API.Tests.Auth;

public class AuthTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
    private readonly AuthController _controller;

    public AuthTests()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        _userManagerMock = new Mock<UserManager<ApplicationUser>>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
        _controller = new AuthController(_userManagerMock.Object, null!, NullLogger<AuthController>.Instance);
    }

    [Fact]
    public async Task Register_ValidData_ReturnsOk()
    {
        _userManagerMock
            .Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), "password123"))
            .ReturnsAsync(IdentityResult.Success);
        _userManagerMock
            .Setup(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), "User"))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _controller.Register(new RegisterDto
        {
            FullName = "Ali", Email = "ali@test.com", Password = "password123"
        });

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsUnauthorized()
    {
        var user = new ApplicationUser { Email = "ali@test.com" };
        _userManagerMock
            .Setup(x => x.FindByEmailAsync("ali@test.com"))
            .ReturnsAsync(user);
        _userManagerMock
            .Setup(x => x.CheckPasswordAsync(user, "wrong"))
            .ReturnsAsync(false);

        var result = await _controller.Login(
            new LoginDto { Email = "ali@test.com", Password = "wrong" });

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}