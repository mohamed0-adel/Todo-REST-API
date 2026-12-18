using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Todo.Models;

namespace Todo.Tests;

public class JwtServiceTests
{
    private const string Key = "dummy-signing-key-only-for-unit-tests";
    private const string Issuer = "todo-tests-issuer";
    private const string Audience = "todo-tests-audience";
    private const string Hash = "dummy-password-hash";

    [Test]
    public void JWT_01_02_03_ProducesHs256TokenVerifiableWithConfiguredKey()
    {
        var handler = new JwtSecurityTokenHandler();
        var token = Service().GenerateToken(TestUser());

        Assert.That(handler.ReadJwtToken(token).Header.Alg, Is.EqualTo(SecurityAlgorithms.HmacSha256));
        Assert.That(handler.ReadJwtToken(token).RawSignature, Is.Not.Empty);
        var identity = handler.ValidateToken(token, Validation(Key), out _);
        Assert.That(identity.Identity!.IsAuthenticated, Is.True);
        Assert.Catch<SecurityTokenException>(() =>
            handler.ValidateToken(token, Validation(new string('z', 40)), out _));
    }

    [Test]
    public void JWT_04_05_06_IncludesUserIdentityAndExactIssuerAndAudience()
    {
        var user = TestUser();
        var handler = new JwtSecurityTokenHandler();
        var token = Service().GenerateToken(user);
        var claims = handler.ValidateToken(token, Validation(Key), out var validatedToken);
        var jwt = (JwtSecurityToken)validatedToken;

        Assert.That(claims.FindFirstValue(ClaimTypes.NameIdentifier), Is.EqualTo(user.Id.ToString()));
        Assert.That(claims.FindFirstValue(ClaimTypes.Name), Is.EqualTo(user.Name));
        Assert.That(claims.FindFirstValue(ClaimTypes.Email), Is.EqualTo(user.Email));
        Assert.That(jwt.Issuer, Is.EqualTo(Issuer));
        Assert.That(jwt.Audiences, Is.EqualTo(new[] { Audience }));
    }

    [TestCase(null, TestName = "JWT_07_ExpirationIsOneHour")]
    [TestCase("5", TestName = "JWT_09_ExpirationCurrentlyRemainsOneHourWhenConfigurationChanges")]
    public void ExpirationIsCurrentlyOneHour(string? expirationMinutes)
    {
        var service = Service(expirationMinutes: expirationMinutes);
        var before = DateTime.UtcNow;
        var token = service.GenerateToken(TestUser());
        var after = DateTime.UtcNow;
        var expires = new JwtSecurityTokenHandler().ReadJwtToken(token).ValidTo;

        Assert.That(expires, Is.InRange(before.AddHours(1).AddSeconds(-1), after.AddHours(1)));
    }

    [Test]
    public void JWT_08_DoesNotIncludePasswordHashOrSigningKey()
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(Service().GenerateToken(TestUser()));

        Assert.That(token.Claims.Select(claim => claim.Type),
            Is.EquivalentTo(new[] { ClaimTypes.Name, ClaimTypes.NameIdentifier, ClaimTypes.Email, "exp", "iss", "aud" }));
        Assert.That(token.Payload.SerializeToJson(), Does.Not.Contain(Hash).And.Not.Contain(Key));
        Assert.That(token.Header.SerializeToJson(), Does.Not.Contain(Hash).And.Not.Contain(Key));
    }

    [Test]
    public void JWT_10_MissingKeyFailsWithSpecificError()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Service(key: null).GenerateToken(TestUser()));
        Assert.That(error!.Message, Is.EqualTo("JWT key is missing."));
    }

    [TestCase("")]
    [TestCase("too-short")]
    public void JWT_11_RejectsEmptyOrUndersizedKey(string key) =>
        Assert.Catch<ArgumentException>(() => Service(key).GenerateToken(TestUser()));

    [Test]
    public void JWT_12_EachUserGetsTheirOwnClaims()
    {
        var service = Service();
        var first = TestUser();
        var second = new User { Id = 55, Name = "Grace", Email = "grace@example.test", Password = Hash };

        foreach (var user in new[] { first, second })
        {
            var claims = new JwtSecurityTokenHandler().ValidateToken(service.GenerateToken(user), Validation(Key), out _);
            Assert.That((claims.FindFirstValue(ClaimTypes.NameIdentifier), claims.FindFirstValue(ClaimTypes.Name),
                claims.FindFirstValue(ClaimTypes.Email)), Is.EqualTo((user.Id.ToString(), user.Name, user.Email)));
        }
    }

    [Test]
    public void JWT_13_UnicodeClaimsSurviveSerialization()
    {
        var user = TestUser();
        user.Name = "علي 日本語";
        user.Email = "élise@exemple.test";
        var claims = new JwtSecurityTokenHandler().ValidateToken(Service().GenerateToken(user), Validation(Key), out _);

        Assert.That(claims.FindFirstValue(ClaimTypes.Name), Is.EqualTo(user.Name));
        Assert.That(claims.FindFirstValue(ClaimTypes.Email), Is.EqualTo(user.Email));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void JWT_14_DirectGenerationCurrentlySerializesNonpositiveUserIds(int id)
    {
        var user = TestUser();
        user.Id = id;
        var token = new JwtSecurityTokenHandler().ReadJwtToken(Service().GenerateToken(user));

        Assert.That(token.Claims.Single(claim => claim.Type == ClaimTypes.NameIdentifier).Value, Is.EqualTo(id.ToString()));
    }

    [TestCase(null, Audience)]
    [TestCase(Issuer, null)]
    [TestCase(null, null)]
    public void JWT_15_DirectGenerationCurrentlyOmitsMissingIssuerOrAudience(string? issuer, string? audience)
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(
            Service(issuer: issuer, audience: audience).GenerateToken(TestUser()));

        Assert.That(token.Issuer, Is.EqualTo(issuer));
        Assert.That(token.Audiences, Is.EqualTo(audience is null ? Array.Empty<string>() : new[] { audience }));
    }

    private static User TestUser() =>
        new() { Id = 12, Name = "Ada", Email = "ada@example.test", Password = Hash };

    private static JwtService Service(string? key = Key, string? issuer = Issuer,
        string? audience = Audience, string? expirationMinutes = null) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = key, ["Jwt:Issuer"] = issuer, ["Jwt:Audience"] = audience,
            ["Jwt:ExpirationMinutes"] = expirationMinutes
        }).Build());

    private static TokenValidationParameters Validation(string key) => new()
    {
        RequireSignedTokens = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
}
