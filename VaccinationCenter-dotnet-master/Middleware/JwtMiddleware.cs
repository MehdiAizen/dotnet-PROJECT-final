using VaccinationCenter.Services;

namespace VaccinationCenter.Middleware
{
    public class JwtMiddleware
    {
        private readonly RequestDelegate _next;

        public JwtMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(HttpContext context, JwtTokenService jwtService)
        {
            var token = context.Request.Headers["Authorization"]
                .FirstOrDefault()?.Split(" ").Last();

            if (token != null)
            {
                var principal = jwtService.ValidateToken(token);
                if (principal != null)
                    context.User = principal;
            }

            await _next(context);
        }
    }
}