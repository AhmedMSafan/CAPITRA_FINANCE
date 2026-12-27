namespace Capitra.Api.Startup;

/// <summary>
/// The Swagger page (Ahmed, 27 Dec 2026), on a development machine only: /swagger lists every API from /openapi/v1.json with Try it out.
/// Sign in with POST /api/sec/auth/login, paste the token in the box at the top, then call any API; the iScore simulator
/// (POST /api/iscore-test/inquiry) needs no token.
/// </summary>
public static class SwaggerPage
{
    public static void MapSwaggerPage(this WebApplication app) =>
        app.MapGet("/swagger", () => Results.Content(Html, "text/html")).AllowAnonymous().ExcludeFromDescription();

    private const string Html = """
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <title>CAPITRA API</title>
          <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5/swagger-ui.css">
          <style>
            body { margin: 0; font-family: system-ui, sans-serif; }
            .cap-bar { display: flex; align-items: center; gap: 12px; padding: 12px 20px; background: #2b4c7e; color: #fff; }
            .cap-bar b { font-size: 16px; font-weight: 600; }
            .cap-bar input { flex: 1; padding: 8px 10px; border: 1px solid #9fb0c3; border-radius: 6px; font-size: 13px; }
            .cap-bar small { color: #dce6f2; }
          </style>
        </head>
        <body>
          <div class="cap-bar">
            <b>CAPITRA API</b>
            <input id="tok" placeholder="Paste the token from POST /api/sec/auth/login here (not needed for the iScore simulator)">
            <small>Development only</small>
          </div>
          <div id="ui"></div>
          <script src="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5/swagger-ui-bundle.js"></script>
          <script>
            const box = document.getElementById('tok');
            box.value = sessionStorage.getItem('capitra.swagger.token') || '';
            box.addEventListener('input', () => sessionStorage.setItem('capitra.swagger.token', box.value.trim()));
            SwaggerUIBundle({
              url: '/openapi/v1.json', dom_id: '#ui', deepLinking: true, tryItOutEnabled: true,
              requestInterceptor: (req) => {
                const t = box.value.trim().replace(/^Bearer\s+/i, '');
                if (t) req.headers['Authorization'] = 'Bearer ' + t;
                return req;
              }
            });
          </script>
        </body>
        </html>
        """;
}
