using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace AptitudeTest.Domain.Entities
{
    public class User : IdentityUser<Guid>, IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;

    }

}

