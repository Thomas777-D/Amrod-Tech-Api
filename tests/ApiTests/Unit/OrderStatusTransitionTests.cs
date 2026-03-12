using Api.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace Api.Tests.Unit;

public class OrderStatusTransitionTests
{
    [Theory]
    // Valid transitions
    [InlineData(OrderStatus.Pending,   OrderStatus.Paid,      true)]
    [InlineData(OrderStatus.Pending,   OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Paid,      OrderStatus.Fulfilled, true)]
    [InlineData(OrderStatus.Paid,      OrderStatus.Cancelled, true)]
    // Invalid transitions
    [InlineData(OrderStatus.Pending,   OrderStatus.Fulfilled, false)]  // must go through Paid
    [InlineData(OrderStatus.Fulfilled, OrderStatus.Paid,      false)]  // terminal
    [InlineData(OrderStatus.Fulfilled, OrderStatus.Cancelled, false)]  // terminal
    [InlineData(OrderStatus.Cancelled, OrderStatus.Pending,   false)]  // terminal
    [InlineData(OrderStatus.Cancelled, OrderStatus.Paid,      false)]  // terminal
    [InlineData(OrderStatus.Paid,      OrderStatus.Pending,   false)]  // backward
    public void IsAllowed_ShouldReturn_ExpectedResult(OrderStatus from, OrderStatus to, bool expected)
    {
        OrderStatusTransitions.IsAllowed(from, to).Should().Be(expected);
    }
}
