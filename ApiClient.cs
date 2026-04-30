using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace WpfApp2
{
    public class ApiClient
    {
        private readonly HttpClient _httpClient;

        public ApiClient(string baseUrl)
        {
            var handler = new HttpClientHandler
            {
                UseCookies = true,
                CookieContainer = new CookieContainer()
            };
            _httpClient = new HttpClient(handler);
            _httpClient.BaseAddress = new Uri(baseUrl);
            _httpClient.Timeout = TimeSpan.FromSeconds(30);
        }

        public async Task<int?> GetUserBalanceAsync(string token)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, "/api/user/balance");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var response = await _httpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("balance", out var balanceElement))
                    {
                        return balanceElement.GetInt32();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"GetUserBalance error: {ex.Message}");
            }
            return null;
        }

        public async Task<ApiResponse> LoginAsync(string username, string password)
        {
            try
            {
                var requestData = new { username, password };
                var json = JsonSerializer.Serialize(requestData);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("/api/login", content);

                if (response.IsSuccessStatusCode)
                {
                    var responseJson = await response.Content.ReadAsStringAsync();
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    return JsonSerializer.Deserialize<ApiResponse>(responseJson, options);
                }
                else
                {
                    var errorJson = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(errorJson);
                    if (doc.RootElement.TryGetProperty("error", out var errorElement))
                        Debug.WriteLine($"Login error: {errorElement.GetString()}");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Login exception: {ex.Message}");
                return null;
            }
        }

        public async Task<ApiResponse> RegisterAsync(string username, string email, string password)
        {
            try
            {
                var requestData = new { username, email, password };
                var json = JsonSerializer.Serialize(requestData);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync("/api/register", content);

                if (response.IsSuccessStatusCode)
                {
                    var responseJson = await response.Content.ReadAsStringAsync();
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    return JsonSerializer.Deserialize<ApiResponse>(responseJson, options);
                }
                else
                {
                    var errorJson = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(errorJson);
                    if (doc.RootElement.TryGetProperty("error", out var errorElement))
                        Debug.WriteLine($"Register error: {errorElement.GetString()}");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Register exception: {ex.Message}");
                return null;
            }
        }

        public async Task<List<Notification>> GetNotificationsAsync(string token)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, "/api/notifications");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var response = await _httpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("notifications", out var notifArray))
                    {
                        var notifications = new List<Notification>();
                        foreach (var item in notifArray.EnumerateArray())
                        {
                            notifications.Add(new Notification
                            {
                                Item = item.GetProperty("item").GetString(),
                                Status = item.GetProperty("status").GetString(),
                                Date = item.GetProperty("date").GetString()
                            });
                        }
                        return notifications;
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine($"GetNotifications error: {ex.Message}"); }
            return new List<Notification>();
        }
        public async Task<ChatMessagesResponse> GetChatMessagesAsync(string token, int lastId)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, $"/api/chat/messages?last_id={lastId}");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var response = await _httpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    return JsonSerializer.Deserialize<ChatMessagesResponse>(json, options);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Get chat messages error: {ex.Message}");
            }
            return null;
        }


        public class ChatMessagesResponse
        {
            public List<ChatMessage> messages { get; set; }
        }
        public async Task<bool> SendChatMessageAsync(string token, string text)
        {
            try
            {
                var requestData = new { text };
                var json = JsonSerializer.Serialize(requestData);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat/send");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                request.Content = content;
                var response = await _httpClient.SendAsync(request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Send chat message error: {ex.Message}");
                return false;
            }
        }
        public async Task<BannerResponse> GetBannerAsync(string token)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, "/api/banner");
                if (!string.IsNullOrEmpty(token))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var response = await _httpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    return JsonSerializer.Deserialize<BannerResponse>(json, options);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"GetBanner error: {ex.Message}");
            }
            return null;
        }

        public class BannerResponse
        {
            public int id { get; set; }
            public string type { get; set; } // text, image, gif
            public string content { get; set; }
            public string title { get; set; }
            public string link { get; set; }
            public string stretch_mode { get; set; }
        }

        public class ApiResponse
        {
            public int user_id { get; set; }


            public string username { get; set; }
            public string email { get; set; }
            public string token { get; set; }
            public int balance { get; set; }
            public string message { get; set; }
        }
    }
}