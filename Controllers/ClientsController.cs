using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClickEntrega.Data;
using ClickEntrega.Models;
using ClickEntrega.Models.DTOs;
using ClickEntrega.Services;

namespace ClickEntrega.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ClientsController : ControllerBase
    {
        private readonly ClickEntregaContext _context;
        private readonly IPasswordHasherService _passwordHasher;
        private readonly ITokenService _tokenService;

        public ClientsController(
            ClickEntregaContext context,
            IPasswordHasherService passwordHasher,
            ITokenService tokenService)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
        }

        [HttpGet]
        [Authorize(Roles = "admin")]
        public async Task<ActionResult<IEnumerable<ClientResponseDto>>> GetClient()
        {
            return await _context.Client
                .AsNoTracking()
                .Select(c => ToClientResponse(c))
                .ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ClientResponseDto>> GetClient(int id)
        {
            var client = await _context.Client.FindAsync(id);

            if (client == null)
            {
                return NotFound();
            }

            return ToClientResponse(client);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutClient(int id, ClientRegisterDto clientInput)
        {
            var currentClientId = User.GetClientId();
            if (currentClientId != id && !User.IsInRole("admin"))
            {
                return Forbid();
            }

            var client = await _context.Client.FindAsync(id);
            if (client == null)
            {
                return NotFound();
            }

            client.Name = clientInput.Name;
            client.Email = clientInput.Email;
            client.Phone = clientInput.Phone;
            client.Address = clientInput.Address;
            client.Preferences = clientInput.Preferences;

            if (!string.IsNullOrWhiteSpace(clientInput.Password))
            {
                client.Password = _passwordHasher.Hash(clientInput.Password);
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ClientExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            return NoContent();
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult<AuthResponseDto<ClientResponseDto>>> PostClient(ClientRegisterDto clientInput)
        {
            if (string.IsNullOrEmpty(clientInput.Password) || clientInput.Password.Length < 6)
            {
                return BadRequest("A senha deve ter pelo menos 6 caracteres.");
            }

            if (await _context.Client.AnyAsync(c => c.Email == clientInput.Email))
            {
                return BadRequest("Email já cadastrado.");
            }

            var client = new Client
            {
                Name = clientInput.Name,
                Email = clientInput.Email,
                Password = _passwordHasher.Hash(clientInput.Password),
                Phone = clientInput.Phone,
                Address = clientInput.Address,
                Preferences = clientInput.Preferences
            };

            _context.Client.Add(client);
            await _context.SaveChangesAsync();

            var userResponse = ToClientResponse(client);
            var token = _tokenService.GenerateClientToken(client.Id, client.Email);
            return CreatedAtAction("GetClient", new { id = client.Id }, new AuthResponseDto<ClientResponseDto>
            {
                Token = token,
                Role = "client",
                User = userResponse
            });
        }

        [HttpPost("Login")]
        [AllowAnonymous]
        public async Task<ActionResult<AuthResponseDto<ClientResponseDto>>> Login([FromBody] LoginDto login)
        {
            var client = await _context.Client
                .FirstOrDefaultAsync(c => c.Email == login.Identifier);

            if (client == null || !_passwordHasher.Verify(login.Password, client.Password))
            {
                return Unauthorized("Email ou senha inválidos.");
            }

            if (_passwordHasher.NeedsRehash(client.Password))
            {
                client.Password = _passwordHasher.Hash(login.Password);
                await _context.SaveChangesAsync();
            }

            var token = _tokenService.GenerateClientToken(client.Id, client.Email);
            return Ok(new AuthResponseDto<ClientResponseDto>
            {
                Token = token,
                Role = "client",
                User = ToClientResponse(client)
            });
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> DeleteClient(int id)
        {
            var client = await _context.Client.FindAsync(id);
            if (client == null)
            {
                return NotFound();
            }

            _context.Client.Remove(client);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool ClientExists(int id)
        {
            return _context.Client.Any(e => e.Id == id);
        }

        private static ClientResponseDto ToClientResponse(Client client)
        {
            return new ClientResponseDto
            {
                Id = client.Id,
                Name = client.Name,
                Email = client.Email,
                Phone = client.Phone,
                Address = client.Address,
                Preferences = client.Preferences
            };
        }
    }
}
