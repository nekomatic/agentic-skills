using Vogen;

namespace Example.CustomerCache;

[ValueObject<Guid>(conversions: Conversions.SystemTextJson | Conversions.EfCoreValueConverter)]
internal readonly partial struct CustomerId
{
    private static Validation Validate(Guid value) =>
        value == Guid.Empty
            ? Validation.Invalid("CustomerId cannot be empty.")
            : Validation.Ok;
}

[EfCoreConverter<CustomerId>]
internal sealed partial class CustomerEfCoreConverters;
