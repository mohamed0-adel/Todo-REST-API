using System.ComponentModel.DataAnnotations;
using Todo.DTOS;
using Todo.Models;

namespace Todo.Tests;

public class DtoValidationTests
{
    [TestCase(null, TestName = "DTO_01_BothTodoDtosRejectNullTitle")]
    [TestCase("", TestName = "DTO_01_BothTodoDtosRejectEmptyTitle")]
    [TestCase(" \t", TestName = "DTO_01_BothTodoDtosRejectWhitespaceTitle")]
    public void TodoTitleIsRequired(string? title) =>
        AssertTodoValidation(title!, null, null, TodoPriority.Low, "Title");

    [TestCase(100, null)]
    [TestCase(101, "Title")]
    public void DTO_02_BothTodoDtosEnforceTitleLength(int length, string? invalidProperty) =>
        AssertTodoValidation(new string('t', length), null, null, TodoPriority.Low, invalidProperty);

    [TestCase(400, null)]
    [TestCase(401, "Description")]
    public void DTO_03_BothTodoDtosEnforceDescriptionLength(int length, string? invalidProperty) =>
        AssertTodoValidation("Task", new string('d', length), null, TodoPriority.Low, invalidProperty);

    [TestCase(null)]
    [TestCase("")]
    public void DTO_04_BothTodoDtosAcceptOptionalDescription(string? description) =>
        AssertTodoValidation("Task", description, null, TodoPriority.Low, null);

    [Test]
    public void DTO_05_BothTodoDtosAcceptNullDueDate() =>
        AssertTodoValidation("Task", "Details", null, TodoPriority.Low, null);

    [Test]
    public void DTO_06_CreateDtoHasExpectedDefaults()
    {
        var dto = new InputTodoListDto();
        Assert.That((dto.Title, dto.Description, dto.Priority, dto.DueDate),
            Is.EqualTo(("", "", TodoPriority.Medium, (DateTime?)null)));
    }

    [Test]
    public void DTO_07_UpdateDtoDefaultsToIncompleteAndLow()
    {
        var dto = new UpdateDto();
        Assert.That(dto.IsCompleted, Is.False);
        Assert.That(dto.Priority, Is.EqualTo(TodoPriority.Low));
    }

    [TestCase(-1)]
    [TestCase(3)]
    [TestCase(int.MaxValue)]
    public void DTO_08_AnnotationsCurrentlyAllowUndefinedPriority(int priority) =>
        AssertTodoValidation("Task", "Details", null, (TodoPriority)priority, null);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void DTO_09_RegistrationNameIsRequired(string? name)
    {
        var dto = ValidRegistration();
        dto.Name = name!;
        AssertValidation(dto, "Name");
    }

    [TestCase(50, null)]
    [TestCase(51, "Name")]
    public void DTO_10_RegistrationNameLength(int length, string? invalidProperty)
    {
        var dto = ValidRegistration();
        dto.Name = new string('n', length);
        AssertValidation(dto, invalidProperty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    [TestCase("malformed.test")]
    [TestCase("missing-domain@")]
    public void DTO_11_RegistrationEmailMustBePresentAndWellFormed(string? email)
    {
        var dto = ValidRegistration();
        dto.Email = email!;
        AssertValidation(dto, "Email");
    }

    [TestCase(254, null)]
    [TestCase(255, "Email")]
    public void DTO_12_RegistrationEmailLength(int length, string? invalidProperty)
    {
        var dto = ValidRegistration();
        dto.Email = EmailWithLength(length);
        AssertValidation(dto, invalidProperty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void DTO_13_RegistrationPasswordIsRequired(string? password)
    {
        var dto = ValidRegistration();
        dto.Password = password!;
        AssertValidation(dto, "Password");
    }

    [TestCase(14, "Password", TestName = "DTO_14_RegistrationRejectsLength14")]
    [TestCase(15, null, TestName = "DTO_14_RegistrationAcceptsLength15")]
    [TestCase(256, null, TestName = "DTO_15_RegistrationAcceptsLength256")]
    [TestCase(257, "Password", TestName = "DTO_15_RegistrationRejectsLength257")]
    public void RegistrationPasswordLength(int length, string? invalidProperty)
    {
        var dto = ValidRegistration();
        dto.Password = new string('p', length);
        AssertValidation(dto, invalidProperty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("malformed.test")]
    public void DTO_16_LoginEmailMustBePresentAndWellFormed(string? email) =>
        AssertValidation(new LoginDto { Email = email!, Password = "test" }, "Email");

    [TestCase(256, null)]
    [TestCase(257, "Email")]
    public void DTO_17_LoginEmailLength(int length, string? invalidProperty) =>
        AssertValidation(new LoginDto { Email = EmailWithLength(length), Password = "test" }, invalidProperty);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void DTO_18_LoginPasswordIsRequired(string? password) =>
        AssertValidation(new LoginDto { Email = "ada@example.test", Password = password! }, "Password");

    [TestCase(256, null, TestName = "DTO_19_LoginAcceptsLength256")]
    [TestCase(257, "Password", TestName = "DTO_19_LoginRejectsLength257")]
    [TestCase(1, null, TestName = "DTO_20_LoginAcceptsShortNonemptyPassword")]
    public void LoginPasswordLength(int length, string? invalidProperty) =>
        AssertValidation(new LoginDto { Email = "ada@example.test", Password = new string('p', length) }, invalidProperty);

    [Test]
    public void DTO_21_QueryHasExpectedDefaults()
    {
        var query = new TodoQueryDto();
        Assert.That((query.PageNumber, query.PageSize, query.SortBy, query.Descending),
            Is.EqualTo((1, 10, "id", false)));
        Assert.That(query.Search, Is.Null);
        Assert.That(query.IsCompleted, Is.Null);
        Assert.That(query.Priority, Is.Null);
    }

    [Test]
    public void DTO_22_NewPageIsEmptyAndHasZeroMetadata()
    {
        var page = new PagedResult<ResponseListDto>();
        Assert.That(page.Items, Is.Empty);
        Assert.That((page.PageNumber, page.PageSize, page.TotalCount, page.TotalPages),
            Is.EqualTo((0, 0, 0, 0)));
    }

    [TestCase(TodoPriority.Low, 0)]
    [TestCase(TodoPriority.Medium, 1)]
    [TestCase(TodoPriority.High, 2)]
    public void DTO_23_PriorityValuesAreStable(TodoPriority priority, int number) =>
        Assert.That((int)priority, Is.EqualTo(number));

    [Test]
    public void DTO_24_NewTodoIsIncompleteWithMediumPriorityAndUtcCreationTime()
    {
        var before = DateTime.UtcNow;
        var entity = new TodoList();
        var after = DateTime.UtcNow;

        Assert.That(entity.IsCompleted, Is.False);
        Assert.That(entity.Priority, Is.EqualTo(TodoPriority.Medium));
        Assert.That(entity.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(entity.CreatedAt, Is.InRange(before, after));
    }

    [Test]
    public void DTO_25_NewUserHasAnEmptyTodoCollection() =>
        Assert.That(new User().TodoLists, Is.Empty);

    private static UserDto ValidRegistration() =>
        new() { Name = "Ada", Email = "ada@example.test", Password = "sample-password-15" };

    private static string EmailWithLength(int length)
    {
        const string suffix = ".example.test";
        var prefix = new string('a', 60) + "@" + new string('b', 60) + "." +
            new string('c', 60) + "." + new string('d', 50) + ".";
        return prefix + new string('e', length - prefix.Length - suffix.Length) + suffix;
    }

    private static void AssertTodoValidation(string title, string? description, DateTime? dueDate,
        TodoPriority priority, string? invalidProperty)
    {
        AssertValidation(new InputTodoListDto
        {
            Title = title, Description = description, DueDate = dueDate, Priority = priority
        }, invalidProperty);
        AssertValidation(new UpdateDto
        {
            Title = title, Description = description, DueDate = dueDate, Priority = priority
        }, invalidProperty);
    }

    private static void AssertValidation(object dto, string? invalidProperty)
    {
        var errors = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(dto, new ValidationContext(dto), errors, validateAllProperties: true);
        Assert.That(isValid, Is.EqualTo(invalidProperty is null), dto.GetType().Name);
        var properties = errors.SelectMany(result => result.MemberNames).Distinct();
        if (invalidProperty is null)
            Assert.That(properties, Is.Empty);
        else
            Assert.That(properties, Is.EqualTo(new[] { invalidProperty }));
    }
}
