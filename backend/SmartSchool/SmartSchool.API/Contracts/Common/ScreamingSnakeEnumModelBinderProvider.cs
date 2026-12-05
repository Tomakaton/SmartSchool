using System.Collections.Frozen;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SmartSchool.API.Contracts.Common;

/// <summary>
/// Binds non-body enum parameters (query, route, form) strictly by their
/// <c>SCREAMING_SNAKE_CASE</c> wire names, rejecting numeric values such as <c>0</c> or <c>99</c>.
/// </summary>
public sealed class ScreamingSnakeEnumModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var enumType = Nullable.GetUnderlyingType(context.Metadata.ModelType) ?? context.Metadata.ModelType;
        if (!enumType.IsEnum || context.BindingInfo.BindingSource == BindingSource.Body)
        {
            return null;
        }

        var binderType = typeof(ScreamingSnakeEnumModelBinder<>).MakeGenericType(enumType);
        return (IModelBinder)Activator.CreateInstance(binderType)!;
    }
}

internal sealed class ScreamingSnakeEnumModelBinder<TEnum> : IModelBinder
    where TEnum : struct, Enum
{
    private static readonly FrozenDictionary<string, TEnum> ByWireName =
        Enum.GetValues<TEnum>()
            .ToFrozenDictionary(
                value => JsonNamingPolicy.SnakeCaseUpper.ConvertName(value.ToString()),
                value => value,
                StringComparer.OrdinalIgnoreCase);

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var modelName = bindingContext.ModelName;
        var valueProviderResult = bindingContext.ValueProvider.GetValue(modelName);
        if (valueProviderResult == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(modelName, valueProviderResult);

        var rawValue = valueProviderResult.FirstValue;
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            if (bindingContext.ModelMetadata.IsReferenceOrNullableType)
            {
                bindingContext.Result = ModelBindingResult.Success(null);
            }
            else
            {
                bindingContext.ModelState.TryAddModelError(
                    modelName,
                    $"The value '{rawValue}' is invalid.");
            }

            return Task.CompletedTask;
        }

        if (ByWireName.TryGetValue(rawValue.Trim(), out var parsed))
        {
            bindingContext.Result = ModelBindingResult.Success(parsed);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(
                modelName,
                $"The value '{rawValue}' is not valid.");
        }

        return Task.CompletedTask;
    }
}
