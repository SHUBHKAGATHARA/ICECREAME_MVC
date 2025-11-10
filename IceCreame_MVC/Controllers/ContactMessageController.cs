using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Text;

namespace IceCreame_MVC.Controllers
{
    public class ContactMessageController : Controller
    {
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public ContactMessageController(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
        {
            _client = httpClientFactory.CreateClient();
            _client.BaseAddress = new Uri("https://localhost:7106/api/");
            _httpContextAccessor = httpContextAccessor;
        }
        
        // Helper method to add JWT token to requests
        private void AddJwtToken()
        {
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token))
            {
                _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                // Call AddJwtToken at the beginning of the action
                AddJwtToken();
                
                var response = await _client.GetAsync("ContactMessage");
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var list = JsonConvert.DeserializeObject<List<ContactMessageModel>>(json);
                    return View(list);
                }

                TempData["Error"] = "Failed to load contact messages.";
                return View(new List<ContactMessageModel>());
            }
            catch (Exception ex)
            {
                TempData["Error"] = "An error occurred while fetching messages: " + ex.Message;
                return View(new List<ContactMessageModel>());
            }
        }

        public async Task<IActionResult> AddEdit(int id = 0)
        {
            try
            {
                // Call AddJwtToken at the beginning of the action
                AddJwtToken();
                
                if (id == 0)
                {
                    // Set default username for new contact messages
                    var model = new ContactMessageModel();
                    var userName = _httpContextAccessor.HttpContext?.Session.GetString("UserName");
                    if (!string.IsNullOrEmpty(userName))
                    {
                        model.Name = userName;
                    }
                    return View(model);
                }

                var response = await _client.GetAsync($"ContactMessage/{id}");
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var model = JsonConvert.DeserializeObject<ContactMessageModel>(json);
                    return View(model);
                }

                TempData["Error"] = "Message not found.";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "An error occurred while loading message: " + ex.Message;
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        public async Task<IActionResult> AddEdit(ContactMessageModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            try
            {
                // Call AddJwtToken at the beginning of the action
                AddJwtToken();
                
                // Set username if not provided
                if (string.IsNullOrEmpty(model.Name))
                {
                    var userName = _httpContextAccessor.HttpContext?.Session.GetString("UserName");
                    if (!string.IsNullOrEmpty(userName))
                    {
                        model.Name = userName;
                    }
                }

                var jsonData = JsonConvert.SerializeObject(model);
                var content = new StringContent(jsonData, Encoding.UTF8, "application/json");

                HttpResponseMessage response;
                if (model.MessageId == 0)
                {
                    response = await _client.PostAsync("ContactMessage", content);
                }
                else
                {
                    response = await _client.PutAsync($"ContactMessage/{model.MessageId}", content);
                }

                if (response.IsSuccessStatusCode)
                    return RedirectToAction("Index");

                ModelState.AddModelError("", "API operation failed.");
                return View(model);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "An error occurred: " + ex.Message);
                return View(model);
            }
        }

        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                // Call AddJwtToken at the beginning of the action
                AddJwtToken();
                
                var response = await _client.DeleteAsync($"ContactMessage/{id}");
                if (!response.IsSuccessStatusCode)
                    TempData["Error"] = "Failed to delete the message.";

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "An error occurred while deleting: " + ex.Message;
                return RedirectToAction("Index");
            }
        }
    }
}
