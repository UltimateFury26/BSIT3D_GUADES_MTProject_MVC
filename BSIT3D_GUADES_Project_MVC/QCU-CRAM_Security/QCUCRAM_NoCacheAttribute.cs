using System;
using System.Web;
using System.Web.Mvc;

namespace BSIT3D_GUADES_Project_MVC.QCUCRAM_Security
{
    /// <summary>
    /// Tells browsers and caches not to store any page. Registered globally in App_Start/FilterConfig.cs,
    /// so it covers every controller (including Error) and every result, redirects included. Pressing Back
    /// after logging out or in then asks the server again instead of showing an old copy of a page.
    /// </summary>
    public class QCUCRAM_NoCacheAttribute : ActionFilterAttribute
    {
        public override void OnResultExecuting(ResultExecutingContext filterContext)
        {
            HttpCachePolicyBase cache = filterContext.HttpContext.Response.Cache;

            cache.SetCacheability(HttpCacheability.NoCache);
            cache.SetNoStore();
            cache.SetExpires(DateTime.UtcNow.AddDays(-1));
            cache.SetRevalidation(HttpCacheRevalidation.AllCaches);

            base.OnResultExecuting(filterContext);
        }
    }
}
