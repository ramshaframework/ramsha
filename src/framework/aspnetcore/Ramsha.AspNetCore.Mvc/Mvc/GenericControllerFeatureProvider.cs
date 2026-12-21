using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Page route convention rewriting selectors for dynamically registered generic Razor Pages.
/// </summary>
public class GenericPageRouteModelConvention : IPageRouteModelConvention
{
    private readonly TypeInfo[] _pageTypes;

    /// <summary>
    /// Initializes a new instance of <see cref="GenericPageRouteModelConvention"/>.
    /// </summary>
    public GenericPageRouteModelConvention(params TypeInfo[] pageTypes)
    {
        _pageTypes = pageTypes;
    }

    /// <inheritdoc />
    public void Apply(PageRouteModel model)
    {
        foreach (var pageType in _pageTypes)
        {
            ConfigurePageRoute(model, pageType);
        }
    }

    private void ConfigurePageRoute(PageRouteModel model, TypeInfo pageType)
    {
        var area = GetArea(pageType);
        var pageName = GetPageName(pageType);

        model.Selectors.Clear();

        model.Selectors.Add(new SelectorModel
        {
            AttributeRouteModel = new AttributeRouteModel
            {
                Template = $"{area}/{pageName}/{{action=Index}}/{{id?}}",
            }
        });
    }

    private string GetArea(TypeInfo pageType)
    {
        return pageType.GetCustomAttribute<AreaAttribute>()?.RouteValue ?? "Identity";
    }

    private string GetPageName(TypeInfo pageType)
    {
        return pageType.Name.Replace("Page", "").Replace("`", "").ToLower();
    }
}

/// <summary>
/// Application feature provider registering explicit controller types (including closed generics).
/// </summary>
public class GenericControllerFeatureProvider(TypeInfo[] controllerTypes) : IApplicationFeatureProvider<ControllerFeature>
{
    /// <inheritdoc />
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        foreach (var controllerType in controllerTypes)
        {
            feature.Controllers.Add(controllerType);
        }
    }
}
