using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using utilisateur.services;

namespace utilisateur.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class TestController : ControllerBase
    {
        private readonly PasswordService _passwordService;

        public TestController(PasswordService passwordService)
        {
            Console.WriteLine("TestController instancié !");
            _passwordService = passwordService;
        }

        [HttpGet("test")]
        public IActionResult Test()
        {
            return Ok("PasswordService résolu avec succès.");
        }
    }
}
