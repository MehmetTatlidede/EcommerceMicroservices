using FluentValidation;

namespace StockService.DTOs;

public record CreateProductRequest(string Name, string Sku, decimal Price, int InitialStock);
public record UpdateStockRequest(int Quantity, string? Note);

public record ProductResponse(
    Guid Id, string Name, string Sku, decimal Price,
    int StockQuantity, int ReservedQuantity, int AvailableQuantity, DateTime CreatedAt);

public record StockTransactionResponse(
    Guid Id, Guid ProductId, Guid? OrderId, string Type,
    int Quantity, int StockBefore, int StockAfter, string? Note, DateTime CreatedAt);

public class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Price).GreaterThan(0);
        RuleFor(x => x.InitialStock).GreaterThanOrEqualTo(0);
    }
}
