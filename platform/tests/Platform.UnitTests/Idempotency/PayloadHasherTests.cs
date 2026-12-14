using Platform.Shared.Idempotency;

namespace Platform.UnitTests.Idempotency;

public class PayloadHasherTests
{
    [Fact]
    public void Key_order_does_not_affect_the_hash()
    {
        var a = PayloadHasher.ComputeHashHex("""{"amount":"100.00","reference":"x"}""");
        var b = PayloadHasher.ComputeHashHex("""{"reference":"x","amount":"100.00"}""");

        Assert.Equal(a, b);
    }

    [Fact]
    public void Whitespace_does_not_affect_the_hash()
    {
        var a = PayloadHasher.ComputeHashHex("""{"amount":"100.00"}""");
        var b = PayloadHasher.ComputeHashHex("""
            {
              "amount": "100.00"
            }
            """);

        Assert.Equal(a, b);
    }

    [Fact]
    public void Different_values_produce_different_hashes()
    {
        var a = PayloadHasher.ComputeHashHex("""{"amount":"100.00"}""");
        var b = PayloadHasher.ComputeHashHex("""{"amount":"100.01"}""");

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Nested_objects_and_arrays_are_canonicalised_too()
    {
        var a = PayloadHasher.ComputeHashHex("""{"outer":{"b":1,"a":2},"list":[1,2,3]}""");
        var b = PayloadHasher.ComputeHashHex("""{"list":[1,2,3],"outer":{"a":2,"b":1}}""");

        Assert.Equal(a, b);
    }

    [Fact]
    public void Hash_is_a_64_character_hex_sha256()
    {
        var hash = PayloadHasher.ComputeHashHex("""{"a":1}""");

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9A-F]+$", hash);
    }
}
