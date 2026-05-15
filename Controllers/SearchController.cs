using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models;
using Rezervacie.Api.Models.DTOs;
using Rezervacie.Api.Services;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using Tables = Rezervacie.Api.Models.Tables;
using Get = Rezervacie.Api.Models.DTOs.Get;
using Patch = Rezervacie.Api.Models.DTOs.Patch;
using Post = Rezervacie.Api.Models.DTOs.Post;
using Delete = Rezervacie.Api.Models.DTOs.Delete;

namespace Rezervacie.Api.Controllers;

[Route("[controller]")]
[ApiController]
public class SearchController : ControllerBase
{
    private readonly ApplicationDbContext db;
    private readonly ILogger<SearchController> _logger;
    private readonly IConfiguration _configuration;

    public SearchController(ApplicationDbContext db, ILogger<SearchController> logger, IConfiguration configuration)
    {
        this.db = db;
        _logger = logger;
        _configuration = configuration;
    }
}