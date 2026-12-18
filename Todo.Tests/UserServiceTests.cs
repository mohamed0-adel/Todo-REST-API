using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moq;
using Todo.DTOS;
using Todo.Models;
using Todo.repos.IUser1;
using Todo.Services;
using Todo.UnitOfWorkFolder;

namespace Todo.Tests;

public class UserServiceTests
{
    private const string Email = "ada@example.test";
    private const string Password = "  A sample Password  ";
    private const string StoredHash = "stored-password-hash";
    private const string NewHash = "new-password-hash";
    private const string Token = "issued-test-token";
    private readonly CancellationToken _cancellation = new CancellationTokenSource().Token;

    private Mock<IUserRepo> _repo = null!;
    private Mock<IPasswordHasher<User>> _hasher = null!;
    private Mock<IJwtService> _jwt = null!;
    private Mock<IUnitOfWork> _work = null!;
    private UserService _service = null!;
    private User _user = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = new(MockBehavior.Strict);
        _hasher = new(MockBehavior.Strict);
        _jwt = new(MockBehavior.Strict);
        _work = new(MockBehavior.Strict);
        _service = new(_repo.Object, _hasher.Object, _jwt.Object, _work.Object);
        _user = new() { Id = 12, Name = "Ada", Email = Email, Password = StoredHash };
    }

    [Test]
    public async Task REG_01_02_03_04_05_07_08_NormalizesAndSavesNewUserInOrderWithoutIssuingToken()
    {
        var dto = Registration();
        var calls = new List<string>();
        User? hashedUser = null;
        User? addedUser = null;
        _repo.Setup(r => r.EmailExistsAsync(Email, _cancellation))
            .Callback(() => calls.Add("lookup")).ReturnsAsync(false);
        _hasher.Setup(h => h.HashPassword(It.IsAny<User>(), Password))
            .Callback<User, string>((user, _) =>
            {
                calls.Add("hash");
                hashedUser = user;
                Assert.That(user.Email, Is.EqualTo(Email));
                Assert.That(user.Name, Is.EqualTo("Ada"));
            }).Returns(NewHash);
        _repo.Setup(r => r.Add(It.IsAny<User>())).Callback<User>(user =>
        {
            calls.Add("add");
            addedUser = user;
            Assert.That(user.Password, Is.EqualTo(NewHash));
        });
        _work.Setup(w => w.SaveChangesAsync(_cancellation))
            .Callback(() => calls.Add("save")).ReturnsAsync(1);

        await _service.RegisterAsync(dto, _cancellation);

        Assert.That(calls, Is.EqualTo(new[] { "lookup", "hash", "add", "save" }));
        Assert.That(addedUser, Is.Not.Null.And.SameAs(hashedUser));
        _jwt.VerifyNoOtherCalls();
    }

    [Test]
    public void REG_06_DuplicateNormalizedEmailPreventsHashAndWrite()
    {
        _repo.Setup(r => r.EmailExistsAsync(Email, _cancellation)).ReturnsAsync(true);

        var error = Assert.ThrowsAsync<DuplicateEmailException>(
            () => _service.RegisterAsync(Registration(), _cancellation));

        Assert.That(error!.Message, Is.EqualTo("Email already exists."));
        _repo.Verify(r => r.EmailExistsAsync(Email, _cancellation), Times.Once);
        _repo.VerifyNoOtherCalls();
        _hasher.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
        _jwt.VerifyNoOtherCalls();
    }

    [Test]
    public void REG_09_LookupFailurePreventsHashAndWrite()
    {
        var failure = new InvalidOperationException("Lookup failed.");
        _repo.Setup(r => r.EmailExistsAsync(Email, _cancellation)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegisterAsync(Registration(), _cancellation)), Is.SameAs(failure));
        _hasher.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void REG_09_LookupCancellationPreventsHashAndWrite()
    {
        var canceled = new CancellationToken(canceled: true);
        _repo.Setup(r => r.EmailExistsAsync(Email, canceled)).Returns(Task.FromCanceled<bool>(canceled));

        AssertCanceled(() => _service.RegisterAsync(Registration(), canceled), canceled);
        _hasher.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void REG_10_HasherFailurePreventsWrite()
    {
        var failure = new InvalidOperationException("Hash failed.");
        _repo.Setup(r => r.EmailExistsAsync(Email, _cancellation)).ReturnsAsync(false);
        _hasher.Setup(h => h.HashPassword(It.IsAny<User>(), Password)).Throws(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegisterAsync(Registration(), _cancellation)), Is.SameAs(failure));
        _repo.Verify(r => r.Add(It.IsAny<User>()), Times.Never);
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void REG_11_RepositoryAddFailurePreventsSave()
    {
        var failure = new InvalidOperationException("Add failed.");
        ArrangeNewUser(_cancellation, allowAdd: false);
        _repo.Setup(r => r.Add(It.IsAny<User>())).Throws(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegisterAsync(Registration(), _cancellation)), Is.SameAs(failure));
        _work.VerifyNoOtherCalls();
    }

    [TestCase(2601, TestName = "REG_12_MapsDuplicateIndexError2601")]
    [TestCase(2627, TestName = "REG_13_MapsUniqueConstraintError2627")]
    public void MapsSqlServerDuplicateToDuplicateEmail(int number)
    {
        ArrangeNewUser(_cancellation);
        _work.Setup(w => w.SaveChangesAsync(_cancellation))
            .ThrowsAsync(new DbUpdateException("Write failed.", SqlErrorWithNumber(number)));

        var error = Assert.ThrowsAsync<DuplicateEmailException>(
            () => _service.RegisterAsync(Registration(), _cancellation));

        Assert.That(error!.Message, Is.EqualTo("Email already exists."));
        _work.Verify(w => w.SaveChangesAsync(_cancellation), Times.Once);
    }

    [TestCase(null, TestName = "REG_14_PropagatesDbUpdateExceptionWithoutSqlError")]
    [TestCase(547, TestName = "REG_14_PropagatesNonDuplicateSqlError")]
    public void PropagatesOtherDatabaseErrors(int? number)
    {
        ArrangeNewUser(_cancellation);
        var failure = number.HasValue
            ? new DbUpdateException("Write failed.", SqlErrorWithNumber(number.Value))
            : new DbUpdateException("Write failed.");
        _work.Setup(w => w.SaveChangesAsync(_cancellation)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<DbUpdateException>(
            () => _service.RegisterAsync(Registration(), _cancellation)), Is.SameAs(failure));
    }

    [Test]
    public void REG_15_PropagatesNonDatabaseSaveError()
    {
        ArrangeNewUser(_cancellation);
        var failure = new InvalidOperationException("Save failed.");
        _work.Setup(w => w.SaveChangesAsync(_cancellation)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegisterAsync(Registration(), _cancellation)), Is.SameAs(failure));
    }

    [Test]
    public void REG_16_PropagatesSaveCancellation()
    {
        var canceled = new CancellationToken(canceled: true);
        ArrangeNewUser(canceled);
        _work.Setup(w => w.SaveChangesAsync(canceled)).Returns(Task.FromCanceled<int>(canceled));

        AssertCanceled(() => _service.RegisterAsync(Registration(), canceled), canceled);
    }

    [TestCase("invalid", "Ada", Password, TestName = "REG_17_DirectCallCurrentlyAcceptsInvalidEmail")]
    [TestCase(Email, "  ", Password, TestName = "REG_17_DirectCallCurrentlyAcceptsBlankName")]
    [TestCase(Email, "Ada", "short", TestName = "REG_17_DirectCallCurrentlyAcceptsShortPassword")]
    public async Task RegistrationCurrentlyReliesOnDtoValidation(string email, string name, string password)
    {
        _repo.Setup(r => r.EmailExistsAsync(email, _cancellation)).ReturnsAsync(false);
        _hasher.Setup(h => h.HashPassword(It.IsAny<User>(), password)).Returns(NewHash);
        _repo.Setup(r => r.Add(It.Is<User>(u => u.Name == name.Trim() && u.Email == email && u.Password == NewHash)));
        _work.Setup(w => w.SaveChangesAsync(_cancellation)).ReturnsAsync(1);

        await _service.RegisterAsync(new() { Email = email, Name = name, Password = password }, _cancellation);

        _repo.Verify(r => r.Add(It.IsAny<User>()), Times.Once);
        _work.Verify(w => w.SaveChangesAsync(_cancellation), Times.Once);
    }

    [TestCase("dto")]
    [TestCase("email")]
    [TestCase("name")]
    public void REG_18_NullRegistrationInputsCurrentlyThrowBeforeHashOrWrite(string missing)
    {
        var dto = Registration();
        if (missing == "dto")
            dto = null!;
        if (missing == "email")
            dto.Email = null!;
        if (missing == "name")
        {
            dto.Name = null!;
            _repo.Setup(r => r.EmailExistsAsync(Email, _cancellation)).ReturnsAsync(false);
        }

        Assert.ThrowsAsync<NullReferenceException>(() => _service.RegisterAsync(dto, _cancellation));
        _repo.Verify(r => r.Add(It.IsAny<User>()), Times.Never);
        _hasher.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public async Task LOGIN_01_02_NormalizesLookupAndReturnsNullForUnknownUser()
    {
        _repo.Setup(r => r.GetByEmail(Email, _cancellation)).ReturnsAsync((User?)null);

        Assert.That(await _service.LoginAsync(Credentials(), _cancellation), Is.Null);
        _repo.Verify(r => r.GetByEmail(Email, _cancellation), Times.Once);
        _hasher.VerifyNoOtherCalls();
        _jwt.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public async Task LOGIN_03_04_17_FailedVerificationUsesOriginalPasswordAndIssuesNoToken()
    {
        ArrangeLogin(PasswordVerificationResult.Failed, _cancellation);

        Assert.That(await _service.LoginAsync(Credentials(), _cancellation), Is.Null);
        _hasher.Verify(h => h.VerifyHashedPassword(_user, StoredHash, Password), Times.Once);
        _hasher.VerifyNoOtherCalls();
        _jwt.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public async Task LOGIN_05_06_16_ReturnsOnlyTokenNameAndEmailWithoutRehash()
    {
        ArrangeLogin(PasswordVerificationResult.Success, _cancellation);
        _jwt.Setup(j => j.GenerateToken(_user)).Returns(Token);

        var result = await _service.LoginAsync(Credentials(), _cancellation);

        Assert.That(result, Is.EqualTo(new LoginResult(Token, _user.Name, Email)));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result));
        Assert.That(json.RootElement.EnumerateObject().Select(property => property.Name),
            Is.EquivalentTo(new[] { "Token", "Name", "Email" }));
        _jwt.Verify(j => j.GenerateToken(_user), Times.Once);
        _hasher.Verify(h => h.HashPassword(It.IsAny<User>(), It.IsAny<string>()), Times.Never);
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public async Task LOGIN_07_08_09_14_RehashesAndAwaitsSaveBeforeIssuingToken()
    {
        ArrangeLogin(PasswordVerificationResult.SuccessRehashNeeded, _cancellation);
        _hasher.Setup(h => h.HashPassword(_user, Password)).Returns(NewHash);
        var saveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishSave = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        _work.Setup(w => w.SaveChangesAsync(_cancellation)).Callback(() =>
        {
            Assert.That(_user.Password, Is.EqualTo(NewHash));
            saveStarted.SetResult();
        }).Returns(finishSave.Task);
        _jwt.Setup(j => j.GenerateToken(_user)).Returns(Token);

        var login = _service.LoginAsync(Credentials(), _cancellation);
        try
        {
            var first = await Task.WhenAny(saveStarted.Task, login).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(first, Is.SameAs(saveStarted.Task));
            Assert.That(login.IsCompleted, Is.False);
            _jwt.VerifyNoOtherCalls();
        }
        finally
        {
            finishSave.TrySetResult(1);
        }

        Assert.That(await login, Is.EqualTo(new LoginResult(Token, _user.Name, Email)));
        _repo.Verify(r => r.GetByEmail(Email, _cancellation), Times.Once);
        _hasher.Verify(h => h.HashPassword(_user, Password), Times.Once);
        _work.Verify(w => w.SaveChangesAsync(_cancellation), Times.Once);
        _jwt.Verify(j => j.GenerateToken(_user), Times.Once);
    }

    [Test]
    public void LOGIN_10_RehashSaveFailurePreventsToken()
    {
        ArrangeLogin(PasswordVerificationResult.SuccessRehashNeeded, _cancellation);
        _hasher.Setup(h => h.HashPassword(_user, Password)).Returns(NewHash);
        var failure = new InvalidOperationException("Save failed.");
        _work.Setup(w => w.SaveChangesAsync(_cancellation)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.LoginAsync(Credentials(), _cancellation)), Is.SameAs(failure));
        _jwt.VerifyNoOtherCalls();
    }

    [TestCase(false, TestName = "LOGIN_11_VerificationFailurePreventsToken")]
    [TestCase(true, TestName = "LOGIN_11_RehashFailurePreventsToken")]
    public void HasherErrorPreventsToken(bool duringRehash)
    {
        var failure = new InvalidOperationException("Hasher failed.");
        _repo.Setup(r => r.GetByEmail(Email, _cancellation)).ReturnsAsync(_user);
        var verify = _hasher.Setup(h => h.VerifyHashedPassword(_user, StoredHash, Password));
        if (duringRehash)
        {
            verify.Returns(PasswordVerificationResult.SuccessRehashNeeded);
            _hasher.Setup(h => h.HashPassword(_user, Password)).Throws(failure);
        }
        else
        {
            verify.Throws(failure);
        }

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.LoginAsync(Credentials(), _cancellation)), Is.SameAs(failure));
        _jwt.VerifyNoOtherCalls();
        _work.VerifyNoOtherCalls();
    }

    [Test]
    public void LOGIN_12_LookupFailurePreventsVerificationAndToken()
    {
        var failure = new InvalidOperationException("Lookup failed.");
        _repo.Setup(r => r.GetByEmail(Email, _cancellation)).ThrowsAsync(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.LoginAsync(Credentials(), _cancellation)), Is.SameAs(failure));
        _hasher.VerifyNoOtherCalls();
        _jwt.VerifyNoOtherCalls();
    }

    [Test]
    public void LOGIN_13_PropagatesJwtGenerationFailure()
    {
        ArrangeLogin(PasswordVerificationResult.Success, _cancellation);
        var failure = new InvalidOperationException("Token failed.");
        _jwt.Setup(j => j.GenerateToken(_user)).Throws(failure);

        Assert.That(Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.LoginAsync(Credentials(), _cancellation)), Is.SameAs(failure));
    }

    [TestCase(false, TestName = "LOGIN_15_LookupCancellationPreventsToken")]
    [TestCase(true, TestName = "LOGIN_15_SaveCancellationPreventsToken")]
    public void CancellationPreventsLoginToken(bool cancelSave)
    {
        var canceled = new CancellationToken(canceled: true);
        if (cancelSave)
        {
            ArrangeLogin(PasswordVerificationResult.SuccessRehashNeeded, canceled);
            _hasher.Setup(h => h.HashPassword(_user, Password)).Returns(NewHash);
            _work.Setup(w => w.SaveChangesAsync(canceled)).Returns(Task.FromCanceled<int>(canceled));
        }
        else
        {
            _repo.Setup(r => r.GetByEmail(Email, canceled)).Returns(Task.FromCanceled<User?>(canceled));
        }

        AssertCanceled(() => _service.LoginAsync(Credentials(), canceled), canceled);
        _jwt.VerifyNoOtherCalls();
    }

    [TestCase(true, TestName = "LOGIN_18_NullDtoCurrentlyThrowsBeforeLookup")]
    [TestCase(false, TestName = "LOGIN_18_NullEmailCurrentlyThrowsBeforeLookup")]
    public void NullDtoOrEmailThrowsBeforeLookup(bool nullDto)
    {
        var dto = nullDto ? null! : new LoginDto { Email = null!, Password = Password };

        Assert.ThrowsAsync<NullReferenceException>(() => _service.LoginAsync(dto, _cancellation));
        _repo.VerifyNoOtherCalls();
        _hasher.VerifyNoOtherCalls();
        _jwt.VerifyNoOtherCalls();
    }

    [Test]
    public async Task LOGIN_18_NullPasswordIsCurrentlyForwardedToHasher()
    {
        _repo.Setup(r => r.GetByEmail(Email, _cancellation)).ReturnsAsync(_user);
        _hasher.Setup(h => h.VerifyHashedPassword(_user, StoredHash, null!))
            .Returns(PasswordVerificationResult.Failed);

        Assert.That(await _service.LoginAsync(new() { Email = Email, Password = null! }, _cancellation), Is.Null);
        _hasher.Verify(h => h.VerifyHashedPassword(_user, StoredHash, null!), Times.Once);
        _jwt.VerifyNoOtherCalls();
    }

    private static UserDto Registration() => new() { Name = "  Ada  ", Email = "  ADA@EXAMPLE.TEST  ", Password = Password };

    private static LoginDto Credentials() => new() { Email = "  ADA@EXAMPLE.TEST  ", Password = Password };

    private void ArrangeNewUser(CancellationToken token, bool allowAdd = true)
    {
        _repo.Setup(r => r.EmailExistsAsync(Email, token)).ReturnsAsync(false);
        _hasher.Setup(h => h.HashPassword(It.IsAny<User>(), Password)).Returns(NewHash);
        if (allowAdd)
            _repo.Setup(r => r.Add(It.IsAny<User>()));
    }

    private void ArrangeLogin(PasswordVerificationResult verification, CancellationToken token)
    {
        _repo.Setup(r => r.GetByEmail(Email, token)).ReturnsAsync(_user);
        _hasher.Setup(h => h.VerifyHashedPassword(_user, StoredHash, Password)).Returns(verification);
    }

    private static void AssertCanceled(AsyncTestDelegate operation, CancellationToken token)
    {
        var error = Assert.CatchAsync<OperationCanceledException>(operation);
        Assert.That(error!.CancellationToken, Is.EqualTo(token));
    }

    private static SqlException SqlErrorWithNumber(int number)
    {
        // SqlClient creates these types internally. Build the provider error without opening a connection.
        const BindingFlags constructors = BindingFlags.Instance | BindingFlags.NonPublic;
        var errorConstructor = typeof(SqlError).GetConstructors(constructors)
            .Single(c => c.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[]
            {
                typeof(int), typeof(byte), typeof(byte), typeof(string),
                typeof(string), typeof(string), typeof(int), typeof(Exception)
            }));
        var error = (SqlError)errorConstructor.Invoke([number, (byte)1, (byte)16, "test",
            "Synthetic provider error.", "test", 1, null]);
        var errors = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;
        typeof(SqlErrorCollection).GetMethod("Add", constructors)!.Invoke(errors, [error]);
        var constructor = typeof(SqlException).GetConstructor(constructors, null,
            [typeof(string), typeof(SqlErrorCollection), typeof(Exception), typeof(Guid)], null)!;
        var exception = (SqlException)constructor.Invoke(["Synthetic provider error.", errors, null, Guid.Empty]);
        Assert.That(exception.Number, Is.EqualTo(number));
        return exception;
    }
}
