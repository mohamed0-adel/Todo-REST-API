using Moq;
using Todo.DTOS;
using Todo.Exceptions;
using Todo.Models;
using Todo.repos.TodoListRepo;
using Todo.Services;
using Todo.UnitOfWorkFolder;

namespace Todo.Tests;

public class TodoServiceMutationTests
{
    private const int Owner = 31;
    private const int Id = 17;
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

    [TestCase(null, TestName = "CREATE_01_RejectsNullTitle")]
    [TestCase("", TestName = "CREATE_01_RejectsEmptyTitle")]
    [TestCase("   ", TestName = "CREATE_01_RejectsSpaces")]
    [TestCase("\t", TestName = "CREATE_01_RejectsTab")]
    [TestCase("\n", TestName = "CREATE_01_RejectsNewline")]
    public void CreateRejectsMissingTitle(string? title) =>
        AssertInvalidCreate(new() { Title = title! }, "Title", "Title is required.");

    [TestCase(1)]
    [TestCase(100)]
    public async Task CREATE_02_AcceptsTitleLengthBoundary(int length)
    {
        var title = new string('a', length);
        var (entity, response) = await Create(new() { Title = title });
        Assert.That(entity.Title, Is.EqualTo(title));
        Assert.That(response.Title, Is.EqualTo(title));
    }

    [Test]
    public void CREATE_03_RejectsTitleLength101() =>
        AssertInvalidCreate(new() { Title = new string('a', 101) }, "Title", "Title must not exceed 100 characters.");

    [Test]
    public async Task CREATE_04_AcceptsDescriptionLength500()
    {
        var description = new string('d', 500);
        var (entity, response) = await Create(new() { Title = "Task", Description = description });
        Assert.That(entity.Description, Is.EqualTo(description));
        Assert.That(response.Description, Is.EqualTo(description));
    }

    [Test]
    public void CREATE_04_RejectsDescriptionLength501() =>
        AssertInvalidCreate(new() { Title = "Task", Description = new string('d', 501) },
            "Description", "Description must not exceed 500 characters.");

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Buy milk")]
    public async Task CREATE_05_CopiesDescription(string? description)
    {
        var (entity, response) = await Create(new() { Title = "Task", Description = description });
        Assert.That(entity.Description, Is.EqualTo(description));
        Assert.That(response.Description, Is.EqualTo(description));
    }

    [TestCase(-1)]
    [TestCase(3)]
    [TestCase(int.MaxValue)]
    public void CREATE_06_RejectsUndefinedPriority(int priority) =>
        AssertInvalidCreate(new() { Title = "Task", Priority = (TodoPriority)priority },
            "Priority", "Invalid priority value.");

    [Test]
    public void CREATE_07_ReportsTitleErrorFirst() =>
        AssertInvalidCreate(new() { Title = "", Description = new string('d', 501), Priority = (TodoPriority)3 },
            "Title", "Title is required.");

    [TestCase("  Task  ", TestName = "CREATE_08_PreservesSurroundingWhitespace")]
    [TestCase("قائمة 📚 l'école <important> 日本語", TestName = "CREATE_26_PreservesUnicodeAndPunctuation")]
    public async Task PreservesTitleText(string title)
    {
        var (entity, response) = await Create(new() { Title = title });
        Assert.That(entity.Title, Is.EqualTo(title));
        Assert.That(response.Title, Is.EqualTo(title));
    }

    [TestCase(TodoPriority.Low)]
    [TestCase(TodoPriority.Medium)]
    [TestCase(TodoPriority.High)]
    public async Task CREATE_09_UsesRequestedEntityPriority(TodoPriority priority)
    {
        var (entity, _) = await Create(new() { Title = "Task", Priority = priority });
        Assert.That(entity.Priority, Is.EqualTo(priority));
    }

    [TestCase(TodoPriority.Low)]
    [TestCase(TodoPriority.Medium)]
    [TestCase(TodoPriority.High)]
    public async Task CREATE_10_ReturnsPersistedPriority(TodoPriority priority)
    {
        var (entity, response) = await Create(new() { Title = "Task", Priority = priority });
        Assert.That(response.Priority, Is.EqualTo(entity.Priority));
    }

    [Test]
    public async Task CREATE_11_OmittedPriorityDefaultsToMediumInEntityAndResponse()
    {
        var (entity, response) = await Create(new() { Title = "Task" });
        Assert.That(entity.Priority, Is.EqualTo(TodoPriority.Medium));
        Assert.That(response.Priority, Is.EqualTo(TodoPriority.Medium));
    }

    [Test]
    public async Task CREATE_12_13_14_15_18_19_20_MapsNewTodoAndSavesAfterAdding()
    {
        var dto = new InputTodoListDto
        {
            Title = "Task", Description = "Details",
            DueDate = new DateTime(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc)
        };
        var before = DateTime.UtcNow;
        var (entity, response) = await Create(dto);
        var after = DateTime.UtcNow;

        Assert.That((entity.Title, entity.Description, entity.DueDate, entity.UserId),
            Is.EqualTo((dto.Title, dto.Description, dto.DueDate, Owner)));
        Assert.That(typeof(InputTodoListDto).GetProperty(nameof(TodoList.UserId)), Is.Null);
        Assert.That(entity.IsCompleted, Is.False);
        Assert.That(entity.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(entity.CreatedAt, Is.InRange(before, after));
        Assert.That(response.Id, Is.EqualTo(Id));
        Assert.That((response.Title, response.Description, response.IsCompleted, response.CreatedAt, response.DueDate),
            Is.EqualTo((entity.Title, entity.Description, entity.IsCompleted, entity.CreatedAt, entity.DueDate)));
    }

    [TestCase(null, TestName = "CREATE_16_CopiesNullDueDate")]
    [TestCase(-1, TestName = "CREATE_17_CopiesPastDueDate")]
    [TestCase(0, TestName = "CREATE_17_CopiesCurrentDueDate")]
    [TestCase(1, TestName = "CREATE_17_CopiesFutureDueDate")]
    public async Task CopiesDueDate(int? daysFromNow)
    {
        var dueDate = daysFromNow.HasValue ? DateTime.UtcNow.AddDays(daysFromNow.Value) : (DateTime?)null;
        var (entity, response) = await Create(new() { Title = "Task", DueDate = dueDate });
        Assert.That(entity.DueDate, Is.EqualTo(dueDate));
        Assert.That(response.DueDate, Is.EqualTo(dueDate));
    }

    [Test]
    public void CREATE_21_AddFailurePreventsSave()
    {
        var failure = new InvalidOperationException("Add failed.");
        _repo.Setup(r => r.AddTodoList(It.IsAny<TodoList>())).Throws(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.AddTodoListAsync(new() { Title = "Task" }, Owner, _token)), Is.SameAs(failure));
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void CREATE_22_PropagatesSaveFailure()
    {
        var failure = new InvalidOperationException("Save failed.");
        _repo.Setup(r => r.AddTodoList(It.IsAny<TodoList>()));
        _work.Setup(w => w.SaveChangesAsync(_token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.AddTodoListAsync(new() { Title = "Task" }, Owner, _token)), Is.SameAs(failure));
        _work.Verify(w => w.SaveChangesAsync(_token), Times.Once);
    }

    [Test]
    public void CREATE_23_PropagatesSaveCancellation()
    {
        var canceled = new CancellationToken(canceled: true);
        _repo.Setup(r => r.AddTodoList(It.IsAny<TodoList>()));
        _work.Setup(w => w.SaveChangesAsync(canceled)).Returns(Task.FromCanceled<int>(canceled));

        AssertCanceled(() => _service.AddTodoListAsync(new() { Title = "Task" }, Owner, canceled), canceled);
    }

    [Test]
    public async Task CREATE_24_CurrentlyReturnsResultWhenSaveReportsZeroRows()
    {
        var (_, response) = await Create(new() { Title = "Task" }, rowsSaved: 0);
        Assert.That(response.Title, Is.EqualTo("Task"));
    }

    [Test]
    public void CREATE_25_NullDtoThrowsBeforeAnyDependencyCall()
    {
        Assert.ThrowsAsync<NullReferenceException>(() => _service.AddTodoListAsync(null!, Owner, _token));
        AssertNoCalls();
    }

    [TestCase(null, TestName = "UPD_01_RejectsNullTitle")]
    [TestCase("", TestName = "UPD_01_RejectsEmptyTitle")]
    [TestCase(" \t\n", TestName = "UPD_01_RejectsWhitespaceTitle")]
    public void UpdateRejectsMissingTitle(string? title) =>
        AssertInvalidUpdate(new() { Title = title! }, "Title");

    [TestCase(1)]
    [TestCase(50)]
    [TestCase(100)]
    public Task UPD_02_AcceptsTitleLength(int length) =>
        AssertSuccessfulUpdate(new() { Title = new string('a', length) });

    [Test]
    public void UPD_03_RejectsTitleLength101() =>
        AssertInvalidUpdate(new() { Title = new string('a', 101) }, "Title");

    [TestCase(null)]
    [TestCase(0)]
    [TestCase(500)]
    public Task UPD_04_AcceptsDescriptionBoundary(int? length) =>
        AssertSuccessfulUpdate(new() { Title = "Task", Description = length.HasValue ? new string('d', length.Value) : null });

    [Test]
    public void UPD_04_RejectsDescriptionLength501() =>
        AssertInvalidUpdate(new() { Title = "Task", Description = new string('d', 501) }, "Description");

    [TestCase(TodoPriority.Low)]
    [TestCase(TodoPriority.Medium)]
    [TestCase(TodoPriority.High)]
    public Task UPD_05_ForwardsEveryDefinedPriority(TodoPriority priority) =>
        AssertSuccessfulUpdate(new() { Title = "Task", Priority = priority });

    [TestCase(-1)]
    [TestCase(3)]
    [TestCase(int.MaxValue)]
    public void UPD_06_RejectsUndefinedPriority(int priority) =>
        AssertInvalidUpdate(new() { Title = "Task", Priority = (TodoPriority)priority }, "Priority");

    [Test]
    public Task UPD_07_10_ReturnsTrueAndSavesOnceWithOriginalArguments() =>
        AssertSuccessfulUpdate(new() { Title = "Task" });

    [TestCase(Owner, TestName = "UPD_08_MissingTodoSkipsSave")]
    [TestCase(Owner + 1, TestName = "UPD_09_OtherOwnersTodoSkipsSave")]
    public async Task UpdateReturnsFalseWhenRepositoryFindsNoMatch(int owner)
    {
        var dto = new UpdateDto { Title = "Task" };
        _repo.Setup(r => r.UpdateTodoListAsync(Id, dto, owner, _token)).ReturnsAsync(false);

        Assert.That(await _service.UpdateTodoListAsync(Id, dto, owner, _token), Is.False);
        _repo.Verify(r => r.UpdateTodoListAsync(Id, dto, owner, _token), Times.Once);
        _work.VerifyNoOtherCalls();
    }

    [TestCase(true)]
    [TestCase(false)]
    public Task UPD_11_ForwardsRequestedCompletion(bool completed) =>
        AssertSuccessfulUpdate(new() { Title = "Task", IsCompleted = completed });

    [TestCase(null, TestName = "UPD_12_ForwardsClearedDueDate")]
    [TestCase(-1, TestName = "UPD_12_ForwardsPastDueDate")]
    [TestCase(1, TestName = "UPD_12_ForwardsFutureDueDate")]
    public Task ForwardsRequestedDueDate(int? daysFromNow) =>
        AssertSuccessfulUpdate(new()
        {
            Title = "Task",
            DueDate = daysFromNow.HasValue ? DateTime.UtcNow.AddDays(daysFromNow.Value) : null
        });

    [TestCase("New description")]
    [TestCase(null)]
    public Task UPD_13_ForwardsSetOrClearedDescription(string? description) =>
        AssertSuccessfulUpdate(new() { Title = "Task", Description = description });

    [Test]
    public void UPD_14_PropagatesRepositoryFailureWithoutSaving()
    {
        var dto = new UpdateDto { Title = "Task" };
        var failure = new InvalidOperationException("Update failed.");
        _repo.Setup(r => r.UpdateTodoListAsync(Id, dto, Owner, _token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateTodoListAsync(Id, dto, Owner, _token)), Is.SameAs(failure));
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void UPD_15_PropagatesSaveFailure()
    {
        var dto = new UpdateDto { Title = "Task" };
        var failure = new InvalidOperationException("Save failed.");
        _repo.Setup(r => r.UpdateTodoListAsync(Id, dto, Owner, _token)).ReturnsAsync(true);
        _work.Setup(w => w.SaveChangesAsync(_token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateTodoListAsync(Id, dto, Owner, _token)), Is.SameAs(failure));
    }

    [TestCase(false, TestName = "UPD_16_PropagatesRepositoryCancellation")]
    [TestCase(true, TestName = "UPD_16_PropagatesSaveCancellation")]
    public void UpdatePropagatesCancellation(bool cancelSave)
    {
        var dto = new UpdateDto { Title = "Task" };
        var canceled = new CancellationToken(canceled: true);
        _repo.Setup(r => r.UpdateTodoListAsync(Id, dto, Owner, canceled))
            .Returns(cancelSave ? Task.FromResult(true) : Task.FromCanceled<bool>(canceled));
        if (cancelSave)
            _work.Setup(w => w.SaveChangesAsync(canceled)).Returns(Task.FromCanceled<int>(canceled));

        AssertCanceled(() => _service.UpdateTodoListAsync(Id, dto, Owner, canceled), canceled);
        _work.Verify(w => w.SaveChangesAsync(canceled), cancelSave ? Times.Once() : Times.Never());
    }

    [Test]
    public Task UPD_17_CurrentlyReturnsTrueWhenSaveReportsZeroRows() =>
        AssertSuccessfulUpdate(new() { Title = "Task" }, rowsSaved: 0);

    [Test]
    public void UPD_18_NullDtoThrowsBeforeAnyDependencyCall()
    {
        Assert.ThrowsAsync<NullReferenceException>(() => _service.UpdateTodoListAsync(Id, null!, Owner, _token));
        AssertNoCalls();
    }

    [TestCase(0)]
    [TestCase(-1)]
    public Task UPD_18_ForwardsNonpositiveOwnerFromDirectCaller(int owner) =>
        AssertSuccessfulUpdate(new() { Title = "Task" }, owner: owner);

    [TestCase(1, TestName = "DEL_01_04_DeletesAndSavesWithOriginalArguments")]
    [TestCase(0, TestName = "DEL_08_CurrentlyReturnsTrueWhenSaveReportsZeroRows")]
    public async Task DeleteReturnsTrueWhenRepositoryReportsSuccess(int rowsSaved)
    {
        _repo.Setup(r => r.DeleteTodoListAsync(Id, Owner, _token)).ReturnsAsync(true);
        _work.Setup(w => w.SaveChangesAsync(_token)).ReturnsAsync(rowsSaved);

        Assert.That(await _service.DeleteTodoListAsync(Id, Owner, _token), Is.True);
        _repo.Verify(r => r.DeleteTodoListAsync(Id, Owner, _token), Times.Once);
        _work.Verify(w => w.SaveChangesAsync(_token), Times.Once);
    }

    [TestCase(Owner, TestName = "DEL_02_MissingTodoSkipsSave")]
    [TestCase(Owner + 1, TestName = "DEL_03_OtherOwnersTodoSkipsSave")]
    public async Task DeleteReturnsFalseWhenRepositoryFindsNoMatch(int owner)
    {
        _repo.Setup(r => r.DeleteTodoListAsync(Id, owner, _token)).ReturnsAsync(false);

        Assert.That(await _service.DeleteTodoListAsync(Id, owner, _token), Is.False);
        _repo.Verify(r => r.DeleteTodoListAsync(Id, owner, _token), Times.Once);
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void DEL_05_PropagatesRepositoryFailureWithoutSaving()
    {
        var failure = new InvalidOperationException("Delete failed.");
        _repo.Setup(r => r.DeleteTodoListAsync(Id, Owner, _token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.DeleteTodoListAsync(Id, Owner, _token)), Is.SameAs(failure));
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void DEL_06_PropagatesSaveFailure()
    {
        var failure = new InvalidOperationException("Save failed.");
        _repo.Setup(r => r.DeleteTodoListAsync(Id, Owner, _token)).ReturnsAsync(true);
        _work.Setup(w => w.SaveChangesAsync(_token)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.DeleteTodoListAsync(Id, Owner, _token)), Is.SameAs(failure));
    }

    [TestCase(false, TestName = "DEL_07_PropagatesRepositoryCancellation")]
    [TestCase(true, TestName = "DEL_07_PropagatesSaveCancellation")]
    public void DeletePropagatesCancellation(bool cancelSave)
    {
        var canceled = new CancellationToken(canceled: true);
        _repo.Setup(r => r.DeleteTodoListAsync(Id, Owner, canceled))
            .Returns(cancelSave ? Task.FromResult(true) : Task.FromCanceled<bool>(canceled));
        if (cancelSave)
            _work.Setup(w => w.SaveChangesAsync(canceled)).Returns(Task.FromCanceled<int>(canceled));

        AssertCanceled(() => _service.DeleteTodoListAsync(Id, Owner, canceled), canceled);
        _work.Verify(w => w.SaveChangesAsync(canceled), cancelSave ? Times.Once() : Times.Never());
    }

    [Test]
    public async Task DEL_09_SecondDeleteDoesNotSaveAgain()
    {
        _repo.SetupSequence(r => r.DeleteTodoListAsync(Id, Owner, _token)).ReturnsAsync(true).ReturnsAsync(false);
        _work.Setup(w => w.SaveChangesAsync(_token)).ReturnsAsync(1);

        Assert.That(await _service.DeleteTodoListAsync(Id, Owner, _token), Is.True);
        Assert.That(await _service.DeleteTodoListAsync(Id, Owner, _token), Is.False);
        _repo.Verify(r => r.DeleteTodoListAsync(Id, Owner, _token), Times.Exactly(2));
        _work.Verify(w => w.SaveChangesAsync(_token), Times.Once);
    }

    private async Task<(TodoList Entity, ResponseListDto Response)> Create(InputTodoListDto dto, int rowsSaved = 1)
    {
        TodoList? entity = null;
        _repo.Setup(r => r.AddTodoList(It.IsAny<TodoList>())).Callback<TodoList>(todo => entity = todo);
        _work.Setup(w => w.SaveChangesAsync(_token)).Callback(() =>
        {
            Assert.That(entity, Is.Not.Null, "Add must run before SaveChangesAsync.");
            entity!.Id = Id;
        }).ReturnsAsync(rowsSaved);

        var response = await _service.AddTodoListAsync(dto, Owner, _token);

        _repo.Verify(r => r.AddTodoList(It.IsAny<TodoList>()), Times.Once);
        _work.Verify(w => w.SaveChangesAsync(_token), Times.Once);
        return (entity!, response);
    }

    private async Task AssertSuccessfulUpdate(UpdateDto dto, int rowsSaved = 1, int owner = Owner)
    {
        var requested = (dto.Title, dto.Description, dto.Priority, dto.IsCompleted, dto.DueDate);
        _repo.Setup(r => r.UpdateTodoListAsync(Id, dto, owner, _token))
            .Callback<int, UpdateDto, int, CancellationToken>((_, forwarded, _, _) =>
                Assert.That((forwarded.Title, forwarded.Description, forwarded.Priority, forwarded.IsCompleted,
                    forwarded.DueDate), Is.EqualTo(requested)))
            .ReturnsAsync(true);
        _work.Setup(w => w.SaveChangesAsync(_token)).ReturnsAsync(rowsSaved);

        Assert.That(await _service.UpdateTodoListAsync(Id, dto, owner, _token), Is.True);
        _repo.Verify(r => r.UpdateTodoListAsync(Id, dto, owner, _token), Times.Once);
        _work.Verify(w => w.SaveChangesAsync(_token), Times.Once);
    }

    private void AssertInvalidCreate(InputTodoListDto dto, string parameter, string message)
    {
        var error = Assert.ThrowsAsync<TodoValidationException>(() => _service.AddTodoListAsync(dto, Owner, _token));
        Assert.That(error!.ParamName, Is.EqualTo(parameter));
        Assert.That(error.Message, Does.StartWith(message));
        AssertNoCalls();
    }

    private void AssertInvalidUpdate(UpdateDto dto, string parameter)
    {
        var error = Assert.ThrowsAsync<TodoValidationException>(() => _service.UpdateTodoListAsync(Id, dto, Owner, _token));
        Assert.That(error!.ParamName, Is.EqualTo(parameter));
        AssertNoCalls();
    }

    private void AssertNoCalls()
    {
        _repo.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }

    private static void AssertCanceled(AsyncTestDelegate operation, CancellationToken token)
    {
        var error = Assert.CatchAsync<OperationCanceledException>(operation);
        Assert.That(error!.CancellationToken, Is.EqualTo(token));
    }
}
