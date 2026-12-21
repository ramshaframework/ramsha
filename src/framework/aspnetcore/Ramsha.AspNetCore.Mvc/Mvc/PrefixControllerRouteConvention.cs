using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Controller model convention prepending a route template prefix to all attribute-routed selectors.
/// </summary>
/// <param name="prefix">The route prefix to prepend (for example, <c>"api/"</c>).</param>
public class ControllerRoutePrefixAttribute(string prefix) : Attribute, IControllerModelConvention
{
    /// <inheritdoc />
    public void Apply(ControllerModel controller)
    {
        if (!controller.Selectors.Any())
        {
            return;
        }

        foreach (var selector in controller.Selectors)
        {
            if (selector.AttributeRouteModel != null)
            {
                selector.AttributeRouteModel =
                    AttributeRouteModel.CombineAttributeRouteModel(
                        new AttributeRouteModel
                        {
                            Template = prefix
                        },
                        selector.AttributeRouteModel);
            }
        }
    }
}
