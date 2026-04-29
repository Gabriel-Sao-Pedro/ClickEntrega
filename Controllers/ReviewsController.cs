using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClickEntrega.Data;
using ClickEntrega.Models;
using ClickEntrega.Services;

namespace ClickEntrega.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ReviewsController : ControllerBase
    {
        private readonly ClickEntregaContext _context;

        public ReviewsController(ClickEntregaContext context)
        {
            _context = context;
        }

        [HttpGet]
        [Authorize(Roles = "admin")]
        public async Task<ActionResult<IEnumerable<Review>>> GetReviews([FromQuery] int? companyId)
        {
            companyId = User.GetCompanyId();
            var query = _context.Review
                .Include(r => r.Client)
                .Include(r => r.Order)
                .AsQueryable();

            if (companyId.HasValue)
            {
                query = query.Where(r => r.Order != null && r.Order.CompanyId == companyId);
            }

            return await query.OrderByDescending(r => r.Date).ToListAsync();
        }

        [HttpGet("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<ActionResult<Review>> GetReview(int id)
        {
            var review = await _context.Review.Include(r => r.Client).FirstOrDefaultAsync(r => r.Id == id);

            if (review == null)
            {
                return NotFound();
            }

            if (review.Order?.CompanyId != User.GetCompanyId())
            {
                return Forbid();
            }

            return review;
        }

        [HttpPost]
        [Authorize(Roles = "client")]
        public async Task<ActionResult<Review>> PostReview(Review review)
        {
            if (review.ClientId != User.GetClientId())
            {
                return Forbid();
            }

            review.Date = DateTime.Now;
            _context.Review.Add(review);
            await _context.SaveChangesAsync();

            return CreatedAtAction("GetReview", new { id = review.Id }, review);
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> DeleteReview(int id)
        {
            var review = await _context.Review
                .Include(r => r.Order)
                .FirstOrDefaultAsync(r => r.Id == id);
            if (review == null)
            {
                return NotFound();
            }

            if (review.Order?.CompanyId != User.GetCompanyId())
            {
                return Forbid();
            }

            _context.Review.Remove(review);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
