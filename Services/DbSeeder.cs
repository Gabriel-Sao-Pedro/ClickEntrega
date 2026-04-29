using System;
using System.Linq;
using System.Threading.Tasks;
using ClickEntrega.Data;
using ClickEntrega.Models;
using Microsoft.EntityFrameworkCore;

namespace ClickEntrega.Services
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(ClickEntregaContext db, IPasswordHasherService passwordHasher)
        {
            // Empresa SP COMIDA
            var company = await db.Company.FirstOrDefaultAsync(c => c.Name == "SP COMIDA");
            if (company == null)
            {
                company = new Company
                {
                    Name = "SP COMIDA",
                    Password = passwordHasher.Hash("sp123456"),
                    Type = "Restaurante"
                };
                db.Company.Add(company);
                await db.SaveChangesAsync();
            }
            else if (passwordHasher.NeedsRehash(company.Password))
            {
                company.Password = passwordHasher.Hash(company.Password);
                await db.SaveChangesAsync();
            }

            // Categorias básicas
            var categoriasNomes = new[] { "Pratos", "Bebidas", "Sobremesas" };
            var categorias = await db.Category
                .Where(c => c.CompanyId == company.Id && categoriasNomes.Contains(c.Name))
                .ToListAsync();

            foreach (var nome in categoriasNomes)
            {
                if (!categorias.Any(c => c.Name == nome))
                {
                    var nova = new Category { Name = nome, CompanyId = company.Id };
                    db.Category.Add(nova);
                }
            }
            await db.SaveChangesAsync();

            // Recarregar categorias com IDs
            categorias = await db.Category.Where(c => c.CompanyId == company.Id).ToListAsync();
            var catPratos = categorias.FirstOrDefault(c => c.Name == "Pratos");
            var catBebidas = categorias.FirstOrDefault(c => c.Name == "Bebidas");
            var catSobremesas = categorias.FirstOrDefault(c => c.Name == "Sobremesas");

            // Produtos básicos
            await EnsureProductAsync(db, company.Id, catPratos?.Id, "Prato Feito", "Arroz, feijão, bife e salada.", 25.90m, 50, "");
            await EnsureProductAsync(db, company.Id, catPratos?.Id, "Hambúrguer Artesanal", "Pão, hambúrguer 180g, queijo e maionese.", 32.00m, 40, "");
            await EnsureProductAsync(db, company.Id, catBebidas?.Id, "Suco de Laranja", "Suco natural 300ml.", 8.00m, 100, "");
            await EnsureProductAsync(db, company.Id, catBebidas?.Id, "Refrigerante Lata", "350ml.", 7.00m, 120, "");
            await EnsureProductAsync(db, company.Id, catSobremesas?.Id, "Pudim", "Pudim de leite condensado.", 12.00m, 30, "");
        }

        private static async Task EnsureProductAsync(ClickEntregaContext db, int companyId, int? categoryId, string name, string description, decimal price, int stock, string imageUrl)
        {
            if (categoryId == null) return;

            var exists = await db.Product.AnyAsync(p => p.CompanyId == companyId && p.Name == name);
            if (exists) return;

            var p = new Product
            {
                Name = name,
                Description = description,
                Price = price,
                ImageUrl = imageUrl ?? string.Empty,
                StockQuantity = stock,
                CompanyId = companyId,
                CategoryId = categoryId.Value
            };
            db.Product.Add(p);
            await db.SaveChangesAsync();
        }
    }
}
