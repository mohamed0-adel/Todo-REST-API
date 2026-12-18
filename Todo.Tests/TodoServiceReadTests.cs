using Moq;
using Todo.DTOS;
using Todo.repos.TodoListRepo;
using Todo.Services;
using Todo.UnitOfWorkFolder;

namespace Todo.Tests;

public class TodoServiceReadTests
{
    private const int Owner = 31;
    private const int Id = 17;
    private const string Positive = "PageNumber and PageSize must be greater than zero.";
    private const string SizeLimit = "Page size must be between 1 and 100";
    private const string OffsetLimit = "Pagination offset exceeds the allowed limit.";
    private const string RequiredSort = "SortBy is required.";
    private const string InvalidSort = "SortBy must be id or title.";
    private const string InvalidPriority = "Invalid priority value.";

    private readonly CancellationToken _token = new CancellationTokenSource().Token;
    private Mock<ITodoListRepo> _repo = null!;
    private Mock<IUnitOfWork> _work = null!;
    private TodoListService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = new(MockBehavior.Strict);
        _work = new(MockBehavior.Strict);
        _service = new(_repo.Object, _work.Object);
    }

    [Test]
    public async Task LIST_01_02_10_DefaultQueryReturnsOriginalItemsAndMetadataWithoutSaving()
    {
        var query = new TodoQueryDto();
        var page = new PagedResult<ResponseListDto>
        {
            Items = [new() { Id = 1 }, new() { Id = 2 }],
            PageNumber = 1, PageSize = 10, TotalCount = 12, TotalPages = 2
        };
        _repo.Setup(r => r.GetAllTodoListAsync(Owner, query, _token)).ReturnsAsync(page);

        var (result, error) = await _service.GetAllTodoListAsync(Owner, query, _token);

        Assert.That(error, Is.Null);
        Assert.That(result, Is.SameAs(page));
        Assert.That(result!.Items.Select(item => item.Id), Is.EqualTo(new[] { 1, 2 }));
        Assert.That((result.PageNumber, result.PageSize, result.TotalCount, result.TotalPages),
            Is.EqualTo((1, 10, 12, 2)));
        Assert.That((query.PageNumber, query.PageSize, query.SortBy, query.Descending),
            Is.EqualTo((1, 10, "id", false)));
        Assert.That(query.Search, Is.Null);
        Assert.That(query.IsCompleted, Is.Null);
        Assert.That(query.Priority, Is.Null);
        _repo.Verify(r => r.GetAllTodoListAsync(Owner, query, _token), Times.Once);
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public async Task LIST_03_EmptyRepositoryPageRemainsAValidResult()
    {
        var query = new TodoQueryDto();
        var page = new PagedResult<ResponseListDto> { PageNumber = 1, PageSize = 10 };
        await AssertForwarded(query, page: page);
        Assert.That(page.Items, Is.Empty);
    }

    [TestCase(2, 5, TestName = "LIST_04_ForwardsExplicitPageAndSize")]
    [TestCase(1, 1, TestName = "LIST_17_AcceptsMinimumPageSize")]
    [TestCase(1, 100, TestName = "LIST_17_AcceptsMaximumPageSize")]
    [TestCase(21_474_837, 100, TestName = "LIST_19_AcceptsLastPageWithinOffsetLimit")]
    [TestCase(int.MaxValue, 1, TestName = "LIST_21_AcceptsMaximumPageWithSizeOne")]
    public async Task ValidPaginationIsForwarded(int page, int size)
    {
        var query = new TodoQueryDto { PageNumber = page, PageSize = size };
        await AssertForwarded(query);
        Assert.That((query.PageNumber, query.PageSize), Is.EqualTo((page, size)));
    }

    [TestCase(null, null, false, TestName = "LIST_06_07_08_ForwardsNullFiltersAndAscending")]
    [TestCase(false, TodoPriority.Low, true, TestName = "LIST_06_07_08_ForwardsFalseLowAndDescending")]
    [TestCase(true, TodoPriority.Medium, false, TestName = "LIST_06_07_08_ForwardsTrueMediumAndAscending")]
    [TestCase(null, TodoPriority.High, true, TestName = "LIST_06_07_08_ForwardsHighAndDescending")]
    public async Task ForwardsOptionalFilters(bool? completed, TodoPriority? priority, bool descending)
    {
        var query = new TodoQueryDto { IsCompleted = completed, Priority = priority, Descending = descending };
        await AssertForwarded(query);
        Assert.That((query.IsCompleted, query.Priority, query.Descending), Is.EqualTo((completed, priority, descending)));
    }

    [Test]
    public async Task LIST_05_ForwardsUntrimmedSearch()
    {
        var query = new TodoQueryDto { Search = "  Buy milk  " };
        await AssertForwarded(query);
        Assert.That(query.Search, Is.EqualTo("  Buy milk  "));
    }

    [Test]
    public async Task LIST_09_ForwardsCombinedFilters()
    {
        var query = new TodoQueryDto
        {
            Search = "  Buy milk  ", IsCompleted = false, Priority = TodoPriority.High,
            SortBy = " TITLE ", Descending = true, PageNumber = 2, PageSize = 5
        };
        await AssertForwarded(query);
        Assert.That((query.Search, query.IsCompleted, query.Priority, query.SortBy, query.Descending,
            query.PageNumber, query.PageSize),
            Is.EqualTo(("  Buy milk  ", (bool?)false, (TodoPriority?)TodoPriority.High, "title", true, 2, 5)));
    }

    [TestCase("id", "id", TestName = "LIST_22_AcceptsIdSort")]
    [TestCase("title", "title", TestName = "LIST_23_AcceptsTitleSort")]
    [TestCase("ID", "id", TestName = "LIST_24_NormalizesUppercaseId")]
    [TestCase("Title", "title", TestName = "LIST_24_NormalizesMixedCaseTitle")]
    [TestCase("  TITLE  ", "title", TestName = "LIST_24_TrimsAndNormalizesTitle")]
    public async Task NormalizesValidSort(string sort, string expected)
    {
        var query = new TodoQueryDto { SortBy = sort };
        var page = new PagedResult<ResponseListDto>();
        _repo.Setup(r => r.GetAllTodoListAsync(Owner,
            It.Is<TodoQueryDto>(q => q.SortBy == expected), _token)).ReturnsAsync(page);

        var (result, error) = await _service.GetAllTodoListAsync(Owner, query, _token);

        Assert.That(error, Is.Null);
        Assert.That(result, Is.SameAs(page));
        _repo.Verify(r => r.GetAllTodoListAsync(Owner,
            It.Is<TodoQueryDto>(q => q.SortBy == expected), _token), Times.Once);
    }

    [TestCase(0, 10, Positive, TestName = "LIST_11_RejectsZeroPage")]
    [TestCase(-1, 10, Positive, TestName = "LIST_12_RejectsNegativePage")]
    [TestCase(int.MinValue, 10, Positive, TestName = "LIST_12_RejectsMinimumIntPage")]
    [TestCase(1, 0, Positive, TestName = "LIST_13_RejectsZeroSize")]
    [TestCase(1, -1, Positive, TestName = "LIST_14_RejectsNegativeSize")]
    [TestCase(1, int.MinValue, Positive, TestName = "LIST_14_RejectsMinimumIntSize")]
    [TestCase(0, 0, Positive, TestName = "LIST_15_RejectsBothInvalidValues")]
    [TestCase(1, 101, SizeLimit, TestName = "LIST_16_RejectsSize101")]
    [TestCase(1, int.MaxValue, SizeLimit, TestName = "LIST_16_RejectsMaximumIntSize")]
    [TestCase(int.MaxValue, 100, OffsetLimit, TestName = "LIST_18_RejectsUnrepresentableOffset")]
    [TestCase(21_474_838, 100, OffsetLimit, TestName = "LIST_20_RejectsFirstPageAboveOffsetLimit")]
    public Task RejectsInvalidPagination(int page, int size, string expected) =>
        AssertRejected(new() { PageNumber = page, PageSize = size }, expected);

    [TestCase(null, RequiredSort, TestName = "LIST_25_RejectsNullSort")]
    [TestCase("", RequiredSort, TestName = "LIST_25_RejectsEmptySort")]
    [TestCase(" \t", RequiredSort, TestName = "LIST_25_RejectsWhitespaceSort")]
    [TestCase("priority", InvalidSort, TestName = "LIST_26_RejectsPrioritySort")]
    [TestCase("createdAt", InvalidSort, TestName = "LIST_26_RejectsCreationTimeSort")]
    [TestCase("unknown", InvalidSort, TestName = "LIST_26_RejectsUnknownSort")]
    [TestCase("id desc", InvalidSort, TestName = "LIST_27_RejectsInlineDirection")]
    [TestCase("id; --", InvalidSort, TestName = "LIST_27_RejectsPunctuation")]
    public Task RejectsInvalidSort(string? sort, string expected) =>
        AssertRejected(new() { SortBy = sort! }, expected);

    [TestCase(-1)]
    [TestCase(3)]
    [TestCase(int.MaxValue)]
    public Task LIST_28_RejectsUndefinedPriority(int priority) =>
        AssertRejected(new() { Priority = (TodoPriority)priority }, InvalidPriority);

    [Test]
    public Task LIST_29_ValidatesPaginationBeforePriorityAndSort() =>
        AssertRejected(new() { PageNumber = 0, Priority = (TodoPriority)3, SortBy = "" }, Positive);

    [Test]
    public Task LIST_30_ValidatesPriorityBeforeSort() =>
        AssertRejected(new() { Priority = (TodoPriority)3, SortBy = "unknown" }, InvalidPriority);

    [Test]
    public void LIST_31_PropagatesRepositoryFailure()
    {
        var query = new TodoQueryDto();
        var failure = new InvalidOperationException("Read failed.");
        _repo.Setup(r => r.GetAllTodoListAsync(Owner, query, _token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GetAllTodoListAsync(Owner, query, _token)), Is.SameAs(failure));
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void LIST_32_ForwardsCancellationToRepository()
    {
        var query = new TodoQueryDto();
        var canceled = new CancellationToken(canceled: true);
        _repo.Setup(r => r.GetAllTodoListAsync(Owner, query, canceled))
            .Returns(Task.FromCanceled<PagedResult<ResponseListDto>>(canceled));

        var error = Assert.CatchAsync<OperationCanceledException>(
            () => _service.GetAllTodoListAsync(Owner, query, canceled));

        Assert.That(error!.CancellationToken, Is.EqualTo(canceled));
        _repo.Verify(r => r.GetAllTodoListAsync(Owner, query, canceled), Times.Once);
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void LIST_33_NullQueryThrowsBeforeAnyDependencyCall()
    {
        Assert.ThrowsAsync<NullReferenceException>(() => _service.GetAllTodoListAsync(Owner, null!, _token));
        _repo.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }

    [TestCase(0)]
    [TestCase(-1)]
    public Task LIST_34_ForwardsNonpositiveOwnerFromDirectCaller(int owner) => AssertForwarded(new(), owner);

    [Test]
    public async Task GET_01_04_05_ReturnsExactDtoAndForwardsReadArgumentsWithoutSaving()
    {
        var dto = new ResponseListDto
        {
            Id = Id, Priority = TodoPriority.High,
            CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc)
        };
        _repo.Setup(r => r.GetTodoByIdAsync(Id, Owner, _token)).ReturnsAsync(dto);

        Assert.That(await _service.GetTodoByIdAsync(Id, Owner, _token), Is.SameAs(dto));
        _repo.Verify(r => r.GetTodoByIdAsync(Id, Owner, _token), Times.Once);
        _work.VerifyNoOtherCalls();
    }

    [TestCase(Id, Owner, TestName = "GET_02_MissingTodoReturnsNull")]
    [TestCase(Id, Owner + 1, TestName = "GET_03_OtherOwnersTodoReturnsNull")]
    [TestCase(0, Owner, TestName = "GET_06_ForwardsZeroId")]
    [TestCase(-1, Owner, TestName = "GET_06_ForwardsNegativeId")]
    [TestCase(int.MaxValue, Owner, TestName = "GET_06_ForwardsLargeId")]
    public async Task ReturnsNullWhenRepositoryFindsNoMatchingTodo(int id, int owner)
    {
        _repo.Setup(r => r.GetTodoByIdAsync(id, owner, _token)).ReturnsAsync((ResponseListDto?)null);

        Assert.That(await _service.GetTodoByIdAsync(id, owner, _token), Is.Null);
        _repo.Verify(r => r.GetTodoByIdAsync(id, owner, _token), Times.Once);
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void GET_07_PropagatesRepositoryFailure()
    {
        var failure = new InvalidOperationException("Read failed.");
        _repo.Setup(r => r.GetTodoByIdAsync(Id, Owner, _token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GetTodoByIdAsync(Id, Owner, _token)), Is.SameAs(failure));
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void GET_08_PropagatesCancellation()
    {
        var canceled = new CancellationToken(canceled: true);
        _repo.Setup(r => r.GetTodoByIdAsync(Id, Owner, canceled))
            .Returns(Task.FromCanceled<ResponseListDto?>(canceled));

        var failure = Assert.CatchAsync<OperationCanceledException>(
            () => _service.GetTodoByIdAsync(Id, Owner, canceled));

        Assert.That(failure!.CancellationToken, Is.EqualTo(canceled));
        _work.VerifyNoOtherCalls();
    }

    private async Task AssertForwarded(TodoQueryDto query, int owner = Owner, PagedResult<ResponseListDto>? page = null)
    {
        page ??= new();
        _repo.Setup(r => r.GetAllTodoListAsync(owner, query, _token)).ReturnsAsync(page);

        var (result, error) = await _service.GetAllTodoListAsync(owner, query, _token);

        Assert.That(error, Is.Null);
        Assert.That(result, Is.SameAs(page));
        _repo.Verify(r => r.GetAllTodoListAsync(owner, query, _token), Times.Once);
        _work.VerifyNoOtherCalls();
    }

    private async Task AssertRejected(TodoQueryDto query, string expected)
    {
        var (result, error) = await _service.GetAllTodoListAsync(Owner, query, _token);

        Assert.That(result, Is.Null);
        Assert.That(error, Is.EqualTo(expected));
        _repo.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }
}
