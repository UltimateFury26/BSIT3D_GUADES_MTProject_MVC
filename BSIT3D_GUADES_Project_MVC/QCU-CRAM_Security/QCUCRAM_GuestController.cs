using System;
using System.Web.Mvc;

namespace BSIT3D_GUADES_Project_MVC.QCUCRAM_Security
{
    /// <summary>
    /// The MVC equivalent of the "guest page" behaviour in Guades_QCUCram_Login.aspx.cs:
    ///
    ///   * a signed-in user who opens /login or /register with no ?msg= is sent to the
    ///     dashboard for their role (the original redirected to Default.aspx, which then
    ///     chose the dashboard);
    ///   * a signed-in user is ALWAYS sent to their dashboard, even with a ?msg= (so Back to
    ///     /login?msg=loggedout after signing in again cannot show the form); the message travels
    ///     with the redirect and is shown on the dashboard;
    ///   * an admin who opens /login is sent to the admin dashboard, never the student one.
    /// </summary>
    public abstract class QCUCRAM_GuestController : QCUCRAM_BaseController
    {
        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            base.OnActionExecuting(filterContext);

            if (!QCUCRAM_Session.IsAuthenticated) { return; }

            // A guest-only controller may still host one signed-in-only action -
            // AccountController.ChangePassword is the one that does. When the action
            // carries [QCUCRAM_RequireLogin] the guest bounce must not run, otherwise
            // a signed-in user could never open the change-password form.
            bool needsLogin = filterContext.ActionDescriptor
                .GetCustomAttributes(typeof(QCUCRAM_RequireLoginAttribute), true).Length > 0;
            if (needsLogin) { return; }

            // Logout is the whole point of being signed in on this controller: it must run for a
            // signed-in user (GET /logout has no ?msg=, so without this the bounce below sent
            // the user straight back to the dashboard and the session was never cleared).
            if (string.Equals(filterContext.ActionDescriptor.ActionName, "Logout", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string home = QCUCRAM_Session.HomeFor(QCUCRAM_Session.Role);

            // Keep a ?msg= (for example "role" after a wrong-account-type redirect) so the dashboard shows it.
            // Only a known code is passed on, never arbitrary text from the address bar.
            string code = filterContext.HttpContext.Request.QueryString[QCUCRAM_Constants.QueryKeys.Message];
            if (QCUCRAM_Notices.TextFor(code) != null)
            {
                home += (home.IndexOf('?') >= 0 ? "&" : "?") + QCUCRAM_Constants.QueryKeys.Message + "="
                        + Uri.EscapeDataString(code.Trim().ToLowerInvariant());
            }

            filterContext.Result = new RedirectResult(home);
        }
    }
}
