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
    public class CompaniesController : ControllerBase
    {
        private readonly ClickEntregaContext _context;
        private readonly IPasswordHasherService _passwordHasher;
        private readonly ITokenService _tokenService;

        public CompaniesController(
            ClickEntregaContext context,
            IPasswordHasherService passwordHasher,
            ITokenService tokenService)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<CompanyResponseDto>>> GetCompany()
        {
            return Ok(await _context.Company
                .AsNoTracking()
                .Select(c => ToCompanyResponse(c))
                .ToListAsync());
        }

        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<ActionResult<CompanyResponseDto>> GetCompany(int id)
        {
            var company = await _context.Company.FindAsync(id);

            if (company == null)
            {
                return NotFound();
            }

            return Ok(ToCompanyResponse(company));
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult<AuthResponseDto<CompanyResponseDto>>> PostCompany(CompanyRegisterDto companyInput)
        {
            if (await _context.Company.AnyAsync(c => c.Name == companyInput.Name))
            {
                return BadRequest("Nome de empresa já cadastrado.");
            }

            var company = new Company
            {
                Name = companyInput.Name,
                Type = companyInput.Type,
                Password = _passwordHasher.Hash(companyInput.Password)
            };

            _context.Company.Add(company);
            await _context.SaveChangesAsync();

            return CreatedAtAction("GetCompany", new { id = company.Id }, new AuthResponseDto<CompanyResponseDto>
            {
                Token = _tokenService.GenerateCompanyToken(company.Id, company.Name),
                Role = "admin",
                User = ToCompanyResponse(company)
            });
        }

        [HttpPost("Login")]
        [AllowAnonymous]
        public async Task<ActionResult<AuthResponseDto<CompanyResponseDto>>> Login([FromBody] LoginDto login)
        {
            var company = await _context.Company
                .FirstOrDefaultAsync(c => c.Name == login.Identifier);

            if (company == null || !_passwordHasher.Verify(login.Password, company.Password))
            {
                return Unauthorized("Nome ou senha inválidos.");
            }

            if (_passwordHasher.NeedsRehash(company.Password))
            {
                company.Password = _passwordHasher.Hash(login.Password);
                await _context.SaveChangesAsync();
            }

            return Ok(new AuthResponseDto<CompanyResponseDto>
            {
                Token = _tokenService.GenerateCompanyToken(company.Id, company.Name),
                Role = "admin",
                User = ToCompanyResponse(company)
            });
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> DeleteCompany(int id)
        {
            var company = await _context.Company.FindAsync(id);
            if (company == null)
            {
                return NotFound();
            }

            _context.Company.Remove(company);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool CompanyExists(int id)
        {
            return _context.Company.Any(e => e.Id == id);
        }

        private static CompanyResponseDto ToCompanyResponse(Company company)
        {
            return new CompanyResponseDto
            {
                Id = company.Id,
                Name = company.Name,
                Type = company.Type
            };
        }
    }
}
