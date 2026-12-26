using Capitra.Api.Security;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Security;
using Microsoft.AspNetCore.Mvc;

namespace Capitra.Api.Controllers.Adm;

/// <summary>Admin > System Setup > Business Calendar: weekend days and holidays. Reading needs ADM.SETTINGS.VIEW, changes ADM.SETTINGS.EDIT.</summary>
[ApiController]
[Route("api/adm/calendar")]
public sealed class AdmCalendarController(AdmCalendarService calendar) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Adm.SettingsView)]
    public Task<AdmCalendarDto> Get([FromQuery] int? year, CancellationToken cancellationToken) => calendar.GetAsync(year, cancellationToken);

    [HttpPut("weekend")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public Task<AdmCalendarDto> SaveWeekend(AdmWeekendRequest request, CancellationToken cancellationToken) =>
        calendar.SaveWeekendAsync(request, cancellationToken);

    [HttpPost("holidays")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public Task<AdmCalendarDto> AddHoliday(AdmHolidayRequest request, CancellationToken cancellationToken) =>
        calendar.AddHolidayAsync(request, cancellationToken);

    [HttpDelete("holidays/{id:long}")]
    [HasPermission(Permissions.Adm.SettingsEdit)]
    public Task<AdmCalendarDto> DeleteHoliday(long id, CancellationToken cancellationToken) => calendar.DeleteHolidayAsync(id, cancellationToken);
}
