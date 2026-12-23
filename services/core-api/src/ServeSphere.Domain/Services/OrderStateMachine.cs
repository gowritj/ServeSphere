using ServeSphere.Domain.Enums;

namespace ServeSphere.Domain.Services;

public static class OrderStateMachine
{
    public static bool CanTransition(
        OrderStatus current,
        OrderStatus next,
        bool isCustomer,
        bool isStaff)
    {
        if (isStaff)
        {
            if (next == OrderStatus.Cancelled)
            {
                return !isCustomer && current is OrderStatus.Pending or OrderStatus.Confirmed;
            }

            return (current, next) is
                (OrderStatus.Pending, OrderStatus.Confirmed) or
                (OrderStatus.Confirmed, OrderStatus.Preparing) or
                (OrderStatus.Preparing, OrderStatus.Ready) or
                (OrderStatus.Ready, OrderStatus.Completed);
        }

        return isCustomer && current == OrderStatus.Pending && next == OrderStatus.Cancelled;
    }
}
