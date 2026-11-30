using BurgerPix.Api.Domain;
using BurgerPix.Api.Services;

namespace BurgerPix.Tests.Unit;

public class PaymentStatusRulesTests
{
    [Theory]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Approved)]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Declined)]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Expired)]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Cancelled)]
    [InlineData(PaymentStatus.Approved, PaymentStatus.Refunded)]
    public void Allows_valid_transitions(PaymentStatus from, PaymentStatus to) =>
        Assert.True(PaymentStatusRules.CanTransition(from, to));

    [Theory]
    [InlineData(PaymentStatus.Approved, PaymentStatus.Declined)]
    [InlineData(PaymentStatus.Declined, PaymentStatus.Approved)]
    [InlineData(PaymentStatus.Expired, PaymentStatus.Approved)]
    [InlineData(PaymentStatus.Cancelled, PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Refunded, PaymentStatus.Approved)]
    public void Blocks_invalid_transitions(PaymentStatus from, PaymentStatus to) =>
        Assert.False(PaymentStatusRules.CanTransition(from, to));
}

public class PaymentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static Payment NewPendingPayment()
    {
        var order = new Order { Status = OrderStatus.AwaitingPayment };
        var payment = new Payment { Order = order, OrderId = order.Id, Status = PaymentStatus.Pending };
        order.Payments.Add(payment);
        return payment;
    }

    [Fact]
    public void Approving_marks_payment_and_order_as_paid_and_records_event()
    {
        var payment = NewPendingPayment();
        var stampBefore = payment.ConcurrencyStamp;

        var result = payment.ChangeStatus(PaymentStatus.Approved, PaymentEventSource.Simulation, Now, "teste");

        Assert.Equal(StatusChangeResult.Changed, result);
        Assert.Equal(PaymentStatus.Approved, payment.Status);
        Assert.Equal(Now, payment.PaidAt);
        Assert.Equal(OrderStatus.Paid, payment.Order!.Status);
        Assert.NotEqual(stampBefore, payment.ConcurrencyStamp);

        var evt = Assert.Single(payment.Events);
        Assert.Equal(PaymentStatus.Pending, evt.FromStatus);
        Assert.Equal(PaymentStatus.Approved, evt.ToStatus);
        Assert.Equal(PaymentEventSource.Simulation, evt.Source);
    }

    [Theory]
    [InlineData(PaymentStatus.Declined)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Expired)]
    public void Failure_statuses_move_order_to_payment_failed(PaymentStatus failure)
    {
        var payment = NewPendingPayment();

        payment.ChangeStatus(failure, PaymentEventSource.Webhook, Now, "motivo");

        Assert.Equal(OrderStatus.PaymentFailed, payment.Order!.Status);
        Assert.Equal("motivo", payment.FailureReason);
    }

    [Fact]
    public void Same_status_is_idempotent_and_records_nothing()
    {
        var payment = NewPendingPayment();
        payment.ChangeStatus(PaymentStatus.Approved, PaymentEventSource.Webhook, Now);

        var result = payment.ChangeStatus(PaymentStatus.Approved, PaymentEventSource.Webhook, Now.AddSeconds(5));

        Assert.Equal(StatusChangeResult.AlreadyInStatus, result);
        Assert.Single(payment.Events);
    }

    [Fact]
    public void Late_decline_after_approval_is_rejected()
    {
        var payment = NewPendingPayment();
        payment.ChangeStatus(PaymentStatus.Approved, PaymentEventSource.Webhook, Now);

        var result = payment.ChangeStatus(PaymentStatus.Declined, PaymentEventSource.Webhook, Now.AddSeconds(5));

        Assert.Equal(StatusChangeResult.InvalidTransition, result);
        Assert.Equal(PaymentStatus.Approved, payment.Status);
        Assert.Equal(OrderStatus.Paid, payment.Order!.Status);
    }
}

public class PricingRulesTests
{
    [Theory]
    [InlineData(DeliveryType.Pickup, 30.00, 0.00)]
    [InlineData(DeliveryType.Delivery, 30.00, 7.90)]
    [InlineData(DeliveryType.Delivery, 79.99, 7.90)]
    [InlineData(DeliveryType.Delivery, 80.00, 0.00)]
    public void Delivery_fee_rules(DeliveryType type, double subtotal, double expectedFee) =>
        Assert.Equal((decimal)expectedFee, PricingRules.CalculateDeliveryFee(type, (decimal)subtotal));

    [Fact]
    public void Order_code_has_expected_format()
    {
        var code = OrderCodeGenerator.Generate();
        Assert.Matches("^BP-[A-HJ-NP-Z2-9]{6}$", code);
    }
}

public class UserLockoutTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Fifth_wrong_password_locks_for_fifteen_minutes()
    {
        var user = new User();

        for (var i = 1; i < User.MaxFailedLoginAttempts; i++)
        {
            Assert.False(user.RegisterFailedLogin(Now));
        }

        Assert.True(user.RegisterFailedLogin(Now));
        Assert.True(user.IsLockedOut(Now.AddMinutes(14)));
        Assert.False(user.IsLockedOut(Now.AddMinutes(15)));
        Assert.Equal(0, user.FailedLoginAttempts);
    }

    [Fact]
    public void Successful_login_clears_counter_and_lock()
    {
        var user = new User { FailedLoginAttempts = 3, LockoutEndsAt = Now.AddMinutes(5) };

        user.RegisterSuccessfulLogin();

        Assert.Equal(0, user.FailedLoginAttempts);
        Assert.Null(user.LockoutEndsAt);
    }

    [Fact]
    public void New_users_are_customers() => Assert.Equal(UserRole.Customer, new User().Role);
}
