using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Controller model convention that converts the controller name to camelCase.
/// </summary>
public class CamelCaseControllerNameAttribute : Attribute, IControllerModelConvention
{
    /// <inheritdoc />
    public void Apply(ControllerModel controller)
    {
        controller.ControllerName = ToCamelCase(controller.ControllerName);
    }

    private static string ToCamelCase(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        return char.ToLowerInvariant(input[0]) + input.Substring(1);
    }
}
