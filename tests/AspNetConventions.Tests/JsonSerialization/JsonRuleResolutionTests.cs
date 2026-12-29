using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums.Json;
using AspNetConventions.Core.Hooks;
using AspNetConventions.Serialization.Adapters;
using AspNetConventions.Serialization.Configuration;
using Xunit;

namespace AspNetConventions.Tests.JsonSerialization;

/// <summary>
/// How the rules of base types, closed generic types and nullable properties are found and combined.
/// </summary>
public class JsonRuleResolutionTests
{
    public class User
    {
        public string UserName { get; set; } = "the-user";

        public string PasswordHash { get; set; } = "the-hash";
    }

    public class Admin : User;

    public interface IHasNotes
    {
        string InternalNotes { get; }
    }

    public class Ticket : IHasNotes
    {
        public string InternalNotes { get; set; } = "the-notes";
    }

    public class Box<T>
    {
        public T? Content { get; set; }

        public string SecretToken { get; set; } = "the-token";
    }

    public class IntBox : Box<int>;

    public class Shelf
    {
        public Box<int> Numbers { get; set; } = new();

        public Box<string> Words { get; set; } = new();
    }

    public class Visit
    {
        public DateTimeOffset StartedAt { get; set; } = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public DateTimeOffset? DeletedAt { get; set; } = new(2002, 2, 2, 0, 0, 0, TimeSpan.Zero);
    }

    private static string Serialize(
        object value,
        Action<IJsonTypesConfigurationBuilder> rules,
        JsonSerializationHooks? hooks = null)
        => new SystemTextJsonAdapter(new JsonSerializationOptions { ConfigureTypes = rules, Hooks = hooks ?? new() }).Serialize(value);

    [Fact]
    public void DerivedRule_KeepsTheIgnoreOfTheBaseType()
    {
        var json = Serialize(new Admin(), cfg => cfg
            .Type<User>(t => t.Property(x => x.PasswordHash).Ignore())
            .Type<Admin>(t => t.Property(x => x.PasswordHash).Order(3)));

        Assert.DoesNotContain("the-hash", json, StringComparison.Ordinal);
    }

    [Fact]
    public void DerivedRule_InheritsEachSettingItDoesNotSet()
    {
        var json = Serialize(new Admin(), cfg => cfg
            .Type<User>(t => t.Property(x => x.PasswordHash).Name("base").Order(-2))
            .Type<Admin>(t => t.Property(x => x.PasswordHash).Name("derived")));

        Assert.StartsWith("{\"derived\":\"the-hash\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void DerivedRule_CanStillOverrideTheIgnoreOfTheBaseType()
    {
        var json = Serialize(new Admin(), cfg => cfg
            .Type<User>(t => t.Property(x => x.PasswordHash).Ignore())
            .Type<Admin>(t => t.Property(x => x.PasswordHash).Ignore(IgnoreCondition.Never)));

        Assert.Contains("the-hash", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ClassRule_KeepsTheIgnoreOfTheInterface()
    {
        var json = Serialize(new Ticket(), cfg => cfg
            .Type<IHasNotes>(t => t.Property(x => x.InternalNotes).Ignore())
            .Type<Ticket>(t => t.Property(x => x.InternalNotes).Order(3)));

        Assert.DoesNotContain("the-notes", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ClosedGenericRule_OnlyAppliesToThatType()
    {
        Action<IJsonTypesConfigurationBuilder> rules =
            cfg => cfg.Type<Box<int>>(t => t.Property(x => x.SecretToken).Ignore());

        Assert.DoesNotContain("the-token", Serialize(new Box<int>(), rules), StringComparison.Ordinal);
        Assert.DoesNotContain("the-token", Serialize(new IntBox(), rules), StringComparison.Ordinal);
        Assert.Contains("the-token", Serialize(new Box<string>(), rules), StringComparison.Ordinal);
    }

    [Fact]
    public void ClosedGenericRule_WinsOverTheOpenOne()
    {
        var json = Serialize(new Box<int>(), cfg => cfg
            .OpenGenericType<Box<object>>(t => t.Property(x => x.SecretToken).Name("open").Order(-2))
            .Type<Box<int>>(t => t.Property(x => x.SecretToken).Name("closed")));

        Assert.StartsWith("{\"closed\":", json, StringComparison.Ordinal);
    }

    [Fact]
    public void IgnoreType_ClosedGeneric_OnlyAppliesToThatType()
    {
        var json = Serialize(new Shelf(), cfg => cfg.IgnoreType<Box<int>>());

        Assert.DoesNotContain("numbers", json, StringComparison.Ordinal);
        Assert.Contains("words", json, StringComparison.Ordinal);
    }

    [Fact]
    public void IgnoreType_ValueType_AppliesToNullableProperties()
    {
        var json = Serialize(new Visit(), cfg => cfg.IgnoreType<DateTimeOffset>());

        Assert.Equal("{}", json);
    }

    [Fact]
    public void IgnoreType_NullableType_OnlyAppliesToNullableProperties()
    {
        var json = Serialize(new Visit(), cfg => cfg.IgnoreType<DateTimeOffset?>());

        Assert.Contains("2001", json, StringComparison.Ordinal);
        Assert.DoesNotContain("2002", json, StringComparison.Ordinal);
    }

    // A weaker type rule that starts to match nullable properties must not disable the rules that already hid them
    [Theory]
    [InlineData("property")]
    [InlineData("name")]
    [InlineData("hook")]
    public void IgnoreType_OnNullableProperties_DoesNotDisableOtherRules(string hiddenBy)
    {
        var hooks = hiddenBy == "hook"
            ? new JsonSerializationHooks { ShouldSerializeProperty = (_, _, name, _) => name != nameof(Visit.DeletedAt) }
            : null;

        var json = Serialize(new Visit(), cfg =>
        {
            cfg.IgnoreType<DateTimeOffset>(IgnoreCondition.WhenWritingDefault);
            if (hiddenBy == "property")
            {
                cfg.Type<Visit>(t => t.Property(x => x.DeletedAt).Ignore());
            }
            else if (hiddenBy == "name")
            {
                cfg.IgnorePropertyName(nameof(Visit.DeletedAt));
            }
        }, hooks);

        Assert.Contains("2001", json, StringComparison.Ordinal);
        Assert.DoesNotContain("2002", json, StringComparison.Ordinal);
    }

    public class Account
    {
        public User Owner { get; set; } = new();
    }

    [Fact]
    public void NestedSelector_Throws()
        => Assert.Throws<InvalidOperationException>(() => Serialize(new Account(), cfg => cfg
            .Type<Account>(t => t.Property(x => x.Owner.PasswordHash).Ignore())));

    [Fact]
    public void SelectorWithCast_IsAccepted()
    {
        var json = Serialize(new Admin(), cfg => cfg
            .Type<Admin>(t => t.Property(x => (object)((User)x).PasswordHash).Ignore()));

        Assert.DoesNotContain("the-hash", json, StringComparison.Ordinal);
    }
}
