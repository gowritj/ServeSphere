using ServeSphere.Domain.Enums;
using ServeSphere.Domain.Services;

namespace ServeSphere.Tests;

public sealed class OrderDomainTests
{
    [Fact]
    public void CalculateTotalUsesDecimalLineArithmetic()
    {
        var total = OrderPricing.CalculateTotal([
            new OrderPricingLine(12.50m, 3),
            new OrderPricingLine(0.10m, 2)
        ]);

        Assert.Equal(37.70m, total);
    }

    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Confirmed, true, false, true)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.Preparing, true, false, true)]
    [InlineData(OrderStatus.Preparing, OrderStatus.Ready, true, false, true)]
    [InlineData(OrderStatus.Ready, OrderStatus.Completed, true, false, true)]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled, true, false, true)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.Cancelled, true, false, true)]
    [InlineData(OrderStatus.Preparing, OrderStatus.Cancelled, true, false, false)]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled, false, true, true)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.Cancelled, false, true, false)]
    [InlineData(OrderStatus.Pending, OrderStatus.Preparing, true, false, false)]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled, true, true, false)]
    public void StateMachineAllowsOnlyRoleSpecificTransitions(
        OrderStatus current,
        OrderStatus next,
        bool isStaff,
        bool isCustomer,
        bool expected)
    {
        Assert.Equal(expected, OrderStateMachine.CanTransition(current, next, isCustomer, isStaff));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void CalculateLineTotalRejectsOutOfRangeQuantity(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPricing.CalculateLineTotal(1m, quantity));
    }
}
