using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Todo.Controllers;
using Todo.DTOS;
using Todo.Services;

namespace Todo.Tests;

public class TodoControllerTests
{
    private const int Owner = 31;
    private const int Id = 17;
    private readonly CancellationToken _token = new CancellationTokenSource().Token;
    private Mock<ITodoListService> _service = null!;
    private TodoListController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _service = new(MockBehavior.Strict);
        _controller = new(_service.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = Principal(Owner.ToString()) }
            }
        };
    }

    [Test]
    public async Task CT_01_12_ListReturnsPageAndForwardsOwnerQueryAndToken()
    {
        var query = new TodoQueryDto { Search = "milk", PageNumber = 2 };
        var page = new PagedResult<ResponseListDto>();
        _service.Setup(s => s.GetAllTodoListAsync(Owner, query, _token))
            .ReturnsAsync((page, (string?)null));

        var action = await _controller.GetAllTodoList(query, _token);

        Assert.That(action, Is.TypeOf<OkObjectResult>());
        var result = (OkObjectResult)action;
        Assert.That(result.StatusCode, Is.EqualTo(200));
        Assert.That(result.Value, Is.SameAs(page));
        _service.Verify(s => s.GetAllTodoListAsync(Owner, query, _token), Times.Once);
    }

    [Test]
    public async Task CT_02_ListReturnsBadRequestWithExactServiceError()
    {
        var query = new TodoQueryDto { PageNumber = 0 };
        const string error = "PageNumber and PageSize must be greater than zero.";
        _service.Setup(s => s.GetAllTodoListAsync(Owner, query, _token))
            .ReturnsAsync(((PagedResult<ResponseListDto>?)null, error));

        var action = await _controller.GetAllTodoList(query, _token);

        Assert.That(action, Is.TypeOf<BadRequestObjectResult>());
        var result = (BadRequestObjectResult)action;
        Assert.That(result.StatusCode, Is.EqualTo(400));
        Assert.That(result.Value, Is.EqualTo(error));
    }

    [Test]
    public async Task CT_03_12_GetReturnsExactDtoAndForwardsArguments()
    {
        var dto = new ResponseListDto { Id = Id };
        _service.Setup(s => s.GetTodoByIdAsync(Id, Owner, _token)).ReturnsAsync(dto);

        var action = await _controller.GetTodoById(Id, _token);

        Assert.That(action, Is.TypeOf<OkObjectResult>());
        var result = (OkObjectResult)action;
        Assert.That(result.StatusCode, Is.EqualTo(200));
        Assert.That(result.Value, Is.SameAs(dto));
        _service.Verify(s => s.GetTodoByIdAsync(Id, Owner, _token), Times.Once);
    }

    [Test]
    public async Task CT_04_GetReturnsNotFoundWhenServiceReturnsNull()
    {
        _service.Setup(s => s.GetTodoByIdAsync(Id, Owner, _token)).ReturnsAsync((ResponseListDto?)null);

        var action = await _controller.GetTodoById(Id, _token);

        Assert.That(action, Is.TypeOf<NotFoundResult>());
        Assert.That(((NotFoundResult)action).StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task CT_05_06_07_12_CreateReturnsDtoAndGetByIdLocation()
    {
        var dto = new InputTodoListDto { Title = "Task" };
        var created = new ResponseListDto { Id = Id };
        _service.Setup(s => s.AddTodoListAsync(dto, Owner, _token)).ReturnsAsync(created);

        var action = await _controller.AddTodoList(dto, _token);

        Assert.That(action, Is.TypeOf<CreatedAtActionResult>());
        var result = (CreatedAtActionResult)action;
        Assert.That(result.StatusCode, Is.EqualTo(201));
        Assert.That(result.ActionName, Is.EqualTo(nameof(TodoListController.GetTodoById)));
        Assert.That(result.RouteValues!["id"], Is.EqualTo(Id));
        Assert.That(result.Value, Is.SameAs(created));
        _service.Verify(s => s.AddTodoListAsync(dto, Owner, _token), Times.Once);
    }

    [TestCase(true, typeof(NoContentResult), 204, TestName = "CT_08_12_UpdateReturnsNoContentAndForwardsArguments")]
    [TestCase(false, typeof(NotFoundResult), 404, TestName = "CT_09_UpdateReturnsNotFound")]
    public async Task UpdateMapsServiceResult(bool updated, Type expectedType, int statusCode)
    {
        var dto = new UpdateDto { Title = "Task", IsCompleted = true };
        _service.Setup(s => s.UpdateTodoListAsync(Id, dto, Owner, _token)).ReturnsAsync(updated);

        var action = await _controller.UpdateTodoList(Id, dto, _token);

        Assert.That(action, Is.TypeOf(expectedType));
        Assert.That(((StatusCodeResult)action).StatusCode, Is.EqualTo(statusCode));
        _service.Verify(s => s.UpdateTodoListAsync(Id, dto, Owner, _token), Times.Once);
    }

    [TestCase(true, typeof(NoContentResult), 204, TestName = "CT_10_12_DeleteReturnsNoContentAndForwardsArguments")]
    [TestCase(false, typeof(NotFoundResult), 404, TestName = "CT_11_DeleteReturnsNotFound")]
    public async Task DeleteMapsServiceResult(bool deleted, Type expectedType, int statusCode)
    {
        _service.Setup(s => s.DeleteTodoListAsync(Id, Owner, _token)).ReturnsAsync(deleted);

        var action = await _controller.DeleteTodoList(Id, _token);

        Assert.That(action, Is.TypeOf(expectedType));
        Assert.That(((StatusCodeResult)action).StatusCode, Is.EqualTo(statusCode));
        _service.Verify(s => s.DeleteTodoListAsync(Id, Owner, _token), Times.Once);
    }

    [Test]
    public void CT_13_ServiceExceptionPropagates()
    {
        var failure = new InvalidOperationException("Service failed.");
        _service.Setup(s => s.GetTodoByIdAsync(Id, Owner, _token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(() => _controller.GetTodoById(Id, _token)),
            Is.SameAs(failure));
    }

    [TestCase(null, typeof(NullReferenceException), TestName = "CT_14_DirectActionCurrentlyThrowsForMissingOwnerClaim")]
    [TestCase("invalid", typeof(FormatException), TestName = "CT_14_DirectActionCurrentlyThrowsForNonnumericOwnerClaim")]
    public void DirectActionRejectsMissingOrInvalidOwnerClaim(string? identifier, Type exception)
    {
        _controller.ControllerContext.HttpContext.User = Principal(identifier);

        Assert.ThrowsAsync(exception, () => _controller.GetTodoById(Id, _token));
        _service.VerifyNoOtherCalls();
    }

    private static ClaimsPrincipal Principal(string? identifier)
    {
        var identity = new ClaimsIdentity("test");
        if (identifier is not null)
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, identifier));
        return new ClaimsPrincipal(identity);
    }
}

public class UserControllerTests
{
    private readonly CancellationToken _token = new CancellationTokenSource().Token;
    private Mock<IUserService> _service = null!;
    private UserController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _service = new(MockBehavior.Strict);
        _controller = new(_service.Object);
    }

    [Test]
    public async Task CU_01_04_LoginReturnsResultAndForwardsOriginalArguments()
    {
        var dto = new LoginDto { Email = "ada@example.test", Password = "test" };
        var login = new LoginResult("test-token", "Ada", dto.Email);
        _service.Setup(s => s.LoginAsync(dto, _token)).ReturnsAsync(login);

        var action = await _controller.Login(dto, _token);

        Assert.That(action, Is.TypeOf<OkObjectResult>());
        var result = (OkObjectResult)action;
        Assert.That(result.StatusCode, Is.EqualTo(200));
        Assert.That(result.Value, Is.SameAs(login));
        _service.Verify(s => s.LoginAsync(dto, _token), Times.Once);
    }

    [Test]
    public async Task CU_02_LoginFailureReturnsUnauthorizedWithGenericMessage()
    {
        var dto = new LoginDto { Email = "ada@example.test", Password = "bad-password" };
        _service.Setup(s => s.LoginAsync(dto, _token)).ReturnsAsync((LoginResult?)null);

        var action = await _controller.Login(dto, _token);

        Assert.That(action, Is.TypeOf<UnauthorizedObjectResult>());
        var result = (UnauthorizedObjectResult)action;
        Assert.That(result.StatusCode, Is.EqualTo(401));
        Assert.That(result.Value, Is.EqualTo("Invalid email or password."));
    }

    [Test]
    public async Task CU_03_04_RegisterReturnsSuccessAndForwardsOriginalArguments()
    {
        var dto = new UserDto { Name = "Ada", Email = "ada@example.test", Password = "test-password-15" };
        _service.Setup(s => s.RegisterAsync(dto, _token)).Returns(Task.CompletedTask);

        var action = await _controller.Register(dto, _token);

        Assert.That(action, Is.TypeOf<OkObjectResult>());
        var result = (OkObjectResult)action;
        Assert.That(result.StatusCode, Is.EqualTo(200));
        Assert.That(result.Value, Is.EqualTo("User registered successfully."));
        _service.Verify(s => s.RegisterAsync(dto, _token), Times.Once);
    }

    [Test]
    public void CU_05_DuplicateEmailExceptionPropagates()
    {
        var dto = new UserDto();
        var failure = new DuplicateEmailException("Email already exists.");
        _service.Setup(s => s.RegisterAsync(dto, _token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<DuplicateEmailException>(() => _controller.Register(dto, _token)),
            Is.SameAs(failure));
    }

    [Test]
    public void CU_06_UnexpectedLoginExceptionPropagates()
    {
        var dto = new LoginDto();
        var failure = new InvalidOperationException("Login failed.");
        _service.Setup(s => s.LoginAsync(dto, _token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(() => _controller.Login(dto, _token)),
            Is.SameAs(failure));
    }

    [Test]
    public void CU_06_UnexpectedRegistrationExceptionPropagates()
    {
        var dto = new UserDto();
        var failure = new InvalidOperationException("Registration failed.");
        _service.Setup(s => s.RegisterAsync(dto, _token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(() => _controller.Register(dto, _token)),
            Is.SameAs(failure));
    }
}
