using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Controller model convention assigning an explicit controller and route value name.
/// </summary>
/// <param name="name">The controller name to apply.</param>
public class ControllerNameAttribute(string name) : Attribute, IControllerModelConvention
{
    /// <inheritdoc />
    public void Apply(ControllerModel controller)
    {
        controller.ControllerName = name;
        controller.RouteValues["Controller"] = name;
    }
}
