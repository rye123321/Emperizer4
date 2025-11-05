using Microsoft.AspNetCore.Mvc;
using Emperizer.Data;
using Emperizer.Data.Models;

namespace Emperizer.Web.Controllers;

[ApiController]
[Route("api/config")]
public class ConfigController : ControllerBase
{
    private readonly EmperizerDbContext _db;
    public ConfigController(EmperizerDbContext db) => _db = db;

    [HttpGet]
    public ActionResult<ConfigGlobal> Get() => _db.ConfigGlobals.First();
}
