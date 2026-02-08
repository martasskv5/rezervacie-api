using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Rezervacie.Api.Models;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Models.Tables;

namespace Rezervacie.Api.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {

        }

        public DbSet<Reservations> Reservations { get; set; }
        public DbSet<Amenities> Amenities { get; set; }
        public DbSet<PropertyAmenities> PropertyAmenities { get; set; }
        public DbSet<AvailabilityOverrides> AvailabilityOverrides { get; set; }
        public DbSet<Reviews> Reviews { get; set; }
        public DbSet<Properties> Properties { get; set; }
    }
}