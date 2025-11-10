using Newtonsoft.Json;
using System.Text;

namespace IceCreame_MVC.Services
{
    public class AuthService
    {
        private readonly HttpClient _httpClient;

        // ✅ Inject HttpClient using IHttpClientFactory (configured in Program.cs)
        public AuthService(IHttpClientFactory httpClientFactory)
        {
            _httpClient = httpClientFactory.CreateClient("IgnoreSSL");
            // ⚠️ No need to reset BaseAddress here if already set in Program.cs
            // But if you want to ensure, keep it:
            _httpClient.BaseAddress ??= new Uri("https://localhost:7106/api/");
        }

        // ✅ Authenticate user and return JWT response (as raw JSON string)
        public async Task<string?> AuthenticateUserAsync(string username, string password)
        {
            var requestData = new
            {
                UserName = username,  // must match API property
                Password = password
            };

            // 🔑 Serialize request object into JSON
            var content = new StringContent(
                JsonConvert.SerializeObject(requestData),
                Encoding.UTF8,
                "application/json"
            );

            try
            {
                // ✅ Call API → POST: /api/User/login
                HttpResponseMessage response = await _httpClient.PostAsync("User/login", content);

                if (response.IsSuccessStatusCode)
                {
                    // 🎯 Return API response (contains token JSON: { token, role, ... })
                    return await response.Content.ReadAsStringAsync();
                }
            }
            catch (Exception ex)
            {
                // 🚨 Log error (optional) — avoids app crash
                Console.WriteLine($"[AuthService] Error: {ex.Message}");
            }

            return null; // ❌ Authentication failed
        }
    }
}
