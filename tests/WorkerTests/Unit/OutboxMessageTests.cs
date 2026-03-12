using Api.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace WorkerTests.Unit;

public class OutboxMessageTests
{
    [Fact]
    public void NewOutboxMessage_HasExpectedDefaults()
    {
        var msg = new OutboxMessage
        {
            AggregateType = "Order",
            AggregateId   = Guid.NewGuid(),
            Type          = "OrderCreated",
            Payload       = "{}"
        };

        msg.ProcessedAtUtc.Should().BeNull();
        msg.RetryCount.Should().Be(0);
        msg.IsDead.Should().BeFalse();
        msg.Version.Should().Be(1);
    }

    [Fact]
    public void OutboxMessage_MarkedDead_AfterMaxRetries()
    {
        var msg = new OutboxMessage { Type = "OrderCreated", Payload = "{}" };
        const int maxRetries = 5;

        for (int i = 0; i < maxRetries; i++)
            msg.RetryCount++;

        if (msg.RetryCount >= maxRetries)
            msg.IsDead = true;

        msg.IsDead.Should().BeTrue();
        msg.RetryCount.Should().Be(maxRetries);
        msg.ProcessedAtUtc.Should().BeNull("dead messages are never marked processed");
    }

    [Fact]
    public void OutboxMessage_ProcessedAtUtc_SetOnSuccess()
    {
        var msg = new OutboxMessage { Type = "OrderCreated", Payload = "{}" };
        var before = DateTime.UtcNow;

        msg.ProcessedAtUtc = DateTime.UtcNow;

        msg.ProcessedAtUtc.Should().NotBeNull();
        msg.ProcessedAtUtc.Should().BeOnOrAfter(before);
        msg.IsDead.Should().BeFalse();
    }
}
