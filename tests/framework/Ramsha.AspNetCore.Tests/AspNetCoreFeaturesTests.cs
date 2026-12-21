using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Ramsha.AspNetCore;
using Ramsha.AspNetCore.Mvc;
using Ramsha.AspNetCore.Security.Claims;

namespace Ramsha.Tests;

public class AspNetCoreFeaturesTests
{
    private sealed class SampleController;

    [Fact]
    public void CookieService_reads_writes_and_deletes_cookies_and_handles_missing_HttpContext()
    {
        var emptyAccessor = new HttpContextAccessor();
        var emptyService = new RamshaCookieService(emptyAccessor);
        emptyService.SetCookieValue("k", "v");
        emptyService.RemoveCookie("k");
        Assert.Null(emptyService.GetCookieValue("k"));

        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "token=abc123";
        var service = new RamshaCookieService(new HttpContextAccessor { HttpContext = context });

        Assert.Equal("abc123", service.GetCookieValue("token"));
        service.SetCookieValue("session", "xyz", new CookieOptions { HttpOnly = true });
        Assert.Contains("session=xyz", context.Response.Headers.SetCookie.ToString());
        Assert.Contains("httponly", context.Response.Headers.SetCookie.ToString(), StringComparison.OrdinalIgnoreCase);

        service.RemoveCookie("session");
        Assert.Contains("session=;", context.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public void HttpPrincipalAccessor_prefers_HttpContext_User_and_falls_back_to_ambient_principal()
    {
        var httpUser = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "http-user")], "test"));
        var threadUser = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "thread-user")], "test"));

        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = httpUser } };
        var principalAccessor = new HttpPrincipalAccessor(accessor);

        Assert.Same(httpUser, principalAccessor.Principal);

        accessor.HttpContext = null;
        using (principalAccessor.Change(threadUser))
            Assert.Same(threadUser, principalAccessor.Principal);
    }

    [Fact]
    public void CamelCaseControllerNameAttribute_lowercases_first_character()
    {
        var convention = new CamelCaseControllerNameAttribute();
        var model = new ControllerModel(typeof(SampleController).GetTypeInfo(), [])
        {
            ControllerName = "UserProfiles"
        };

        convention.Apply(model);
        Assert.Equal("userProfiles", model.ControllerName);

        model.ControllerName = "";
        convention.Apply(model);
        Assert.Equal("", model.ControllerName);
    }

    [Fact]
    public void ControllerRoutePrefixAttribute_combines_prefix_with_existing_attribute_routes()
    {
        var convention = new ControllerRoutePrefixAttribute("api/v1");
        var model = new ControllerModel(typeof(SampleController).GetTypeInfo(), []);
        model.Selectors.Add(new SelectorModel
        {
            AttributeRouteModel = new AttributeRouteModel { Template = "items" }
        });
        model.Selectors.Add(new SelectorModel { AttributeRouteModel = null });

        convention.Apply(model);

        Assert.Equal("api/v1/items", model.Selectors[0].AttributeRouteModel!.Template);
        Assert.Null(model.Selectors[1].AttributeRouteModel);
    }
}
