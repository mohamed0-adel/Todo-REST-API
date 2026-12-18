using Moq;
using NUnit.Framework;
using Todo.DTOS;
using Todo.repos.TodoListRepo;
using Todo.Services;
using Todo.UnitOfWorkFolder;

public class TodoListServiceTests
{
    private Mock<ITodoListRepo> _mockRepo;
    private Mock<IUnitOfWork> _mockUnitOfWork;
    private TodoListService _service;

    [SetUp]
    public void Setup()
    {
        _mockRepo = new Mock<ITodoListRepo>();
        _mockUnitOfWork = new Mock<IUnitOfWork>();

        _service = new TodoListService(
            _mockRepo.Object,
            _mockUnitOfWork.Object
        );
    }
    [Test]
    public async Task GetAll_ValidParameters_ReturnsTodos()
    {
        // Arrange
        int userId = 1;

        var parameters = new TodoQueryDto
        {
            PageNumber = 1,
            PageSize = 10,
            SortBy = "id"
        };

        var expectedResult = new PagedResult<ResponseListDto>
        {
            TotalCount = 2
        };

        _mockRepo
            .Setup(r => r.GetAllTodoListAsync(
                userId,
                parameters,
                It.IsAny<CancellationToken>()
            ))
            .ReturnsAsync(expectedResult);

        // Act
        var (result, error) = await _service
            .GetAllTodoListAsync(
                userId,
                parameters,
                CancellationToken.None
            );

        // Assert
        Assert.That(error, Is.Null);
        Assert.That(result, Is.SameAs(expectedResult));
    }
}
