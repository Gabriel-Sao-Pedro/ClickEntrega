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
    public class CouriersController : ControllerBase
    {
        private readonly ClickEntregaContext _context;

        public CouriersController(ClickEntregaContext context)
        {
            _context = context;
        }

        [HttpGet]
        [Authorize(Roles = "admin")]
        public async Task<ActionResult<IEnumerable<Courier>>> GetCouriers([FromQuery] int? companyId)
        {
            companyId = User.GetCompanyId();
            var query = _context.Courier.AsQueryable();

            if (companyId.HasValue)
            {
                query = query.Where(c => c.CompanyId == companyId);
            }

            return await query.ToListAsync();
        }

        [HttpGet("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<ActionResult<Courier>> GetCourier(int id)
        {
            var courier = await _context.Courier.FindAsync(id);

            if (courier == null)
            {
                return NotFound();
            }

            var companyId = User.GetCompanyId();
            if (companyId == null || courier.CompanyId != companyId)
            {
                return Forbid();
            }

            return courier;
        }

        [HttpPost]
        [Authorize(Roles = "admin")]
        public async Task<ActionResult<Courier>> PostCourier(CreateCourierDto courierDto)
        {
            var companyId = User.GetCompanyId();
            if (companyId == null)
            {
                return Forbid();
            }

            var courier = new Courier
            {
                Name = courierDto.Name,
                VehicleInfo = courierDto.VehicleInfo,
                Phone = courierDto.Phone,
                CompanyId = companyId.Value
            };

            _context.Courier.Add(courier);
            await _context.SaveChangesAsync();
            return CreatedAtAction("GetCourier", new { id = courier.Id }, courier);
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> PutCourier(int id, Courier courier)
        {
            if (id != courier.Id)
            {
                return BadRequest();
            }

            var companyId = User.GetCompanyId();
            if (companyId == null || courier.CompanyId != companyId)
            {
                return Forbid();
            }

            _context.Entry(courier).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!CourierExists(id))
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

        [HttpDelete("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> DeleteCourier(int id)
        {
            var courier = await _context.Courier.FindAsync(id);
            if (courier == null)
            {
                return NotFound();
            }

            var companyId = User.GetCompanyId();
            if (companyId == null || courier.CompanyId != companyId)
            {
                return Forbid();
            }

            _context.Courier.Remove(courier);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool CourierExists(int id)
        {
            return _context.Courier.Any(e => e.Id == id);
        }
    }
}

