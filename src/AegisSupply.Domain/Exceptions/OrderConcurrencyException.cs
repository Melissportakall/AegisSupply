namespace AegisSupply.Domain.Exceptions;

public sealed class OrderConcurrencyException(Exception? innerException = null)
    : Exception("The order could not be completed because inventory changed concurrently. Please retry.", innerException)
{
}
