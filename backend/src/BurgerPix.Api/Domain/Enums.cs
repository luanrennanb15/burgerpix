namespace BurgerPix.Api.Domain;

/// <summary>Papel do usuário: define o que ele pode fazer na API.</summary>
public enum UserRole
{
    /// <summary>Cliente: faz pedidos e acompanha os próprios pagamentos.</summary>
    Customer = 1,

    /// <summary>Operador: acessa o painel que simula as respostas do gateway (ambiente de testes).</summary>
    Operator = 2,
}

public enum ProductCategory
{
    Burger = 1,
    Side = 2,
    Drink = 3,
    Dessert = 4,
}

public enum DeliveryType
{
    Pickup = 1,
    Delivery = 2,
}

public enum OrderStatus
{
    /// <summary>Pedido criado, aguardando o Pix ser pago.</summary>
    AwaitingPayment = 1,

    /// <summary>Pagamento aprovado.</summary>
    Paid = 2,

    /// <summary>O último pagamento foi recusado, falhou ou expirou. O cliente pode gerar um novo Pix.</summary>
    PaymentFailed = 3,

    /// <summary>Pedido cancelado pelo cliente.</summary>
    Cancelled = 4,

    /// <summary>Pagamento estornado.</summary>
    Refunded = 5,
}

public enum PaymentStatus
{
    Pending = 1,
    Approved = 2,
    Declined = 3,
    Failed = 4,
    Expired = 5,
    Cancelled = 6,
    Refunded = 7,
}

/// <summary>Quem provocou a mudança de status de um pagamento (fica registrado no histórico).</summary>
public enum PaymentEventSource
{
    Api = 1,
    Gateway = 2,
    Webhook = 3,
    Simulation = 4,
    ExpirationJob = 5,
    Customer = 6,
}

public enum StatusChangeResult
{
    Changed = 1,
    AlreadyInStatus = 2,
    InvalidTransition = 3,
}
