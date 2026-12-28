// Local development configuration.
// The Angular dev server calls the ASP.NET Core API on port 5000 of the same host.
// Using the page host (localhost or 127.0.0.1) keeps the authentication cookie on one
// site: a SameSite=Lax cookie is not sent when the page and the API use different hosts.
export const environment = {
  production: false,
  apiUrl: `http://${window.location.hostname}:5000/api/v1`
};
