using System.Diagnostics;
using MyMcDShifts.Services;

var builder = WebApplication.CreateBuilder(args);

// Keep the app bound to loopback and use the same address when launched
// directly from bin\*.exe (launchSettings.json is not applied in that case).
const string localAppUrl = "http://127.0.0.1:5000";
builder.WebHost.UseUrls(localAppUrl);

builder.Services.AddSingleton<MyMcDSessionService>();
builder.Services.AddSingleton<McDonaldsApiService>();
builder.Services.AddHostedService<MyMcDAutoLoginService>();

var restaurantId = builder.Configuration.GetValue<int>("RestaurantId", 400);

var app = builder.Build();

// launchSettings.json only opens a browser when using `dotnet run`.
// This also opens the local UI when the published/debug .exe is started directly.
app.Lifetime.ApplicationStarted.Register(() =>
{
    try
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = localAppUrl,
            UseShellExecute = true
        });
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Nepodařilo se automaticky otevřít lokální aplikaci. Otevři {Url} ručně.", localAppUrl);
    }
});

app.MapGet("/", () => Results.Content($$"""
<!doctype html>
<html lang="cs">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>Směny MyMcD</title>
  <style>
    *{box-sizing:border-box}
    body{margin:0;min-height:100vh;background:#f4f5f6;font-family:Segoe UI,Arial,sans-serif;color:#242424}
    #waiting{font-size:15px;color:#555;text-align:center;padding:24px}
    #app{width:min(1180px,calc(100% - 40px));margin:34px auto;background:#fff;border:1px solid #e5e7e9;border-radius:12px;padding:24px;box-shadow:0 3px 14px rgba(0,0,0,.04)}
    .toolbar{display:flex;align-items:end;justify-content:space-between;gap:20px;margin-bottom:22px}
    h1{font-size:23px;font-weight:650;margin:0 0 5px}
    .subtitle{font-size:13px;color:#777}
    .date-wrap{width:210px;flex-shrink:0}
    label{display:block;font-size:12px;font-weight:650;color:#666;margin-bottom:7px}
    input{width:100%;height:42px;padding:0 12px;border:1px solid #d5d8db;border-radius:7px;font:inherit;font-size:14px;background:#fff;color:#222}
    input:focus{outline:2px solid #ffbc0d;border-color:#ffbc0d}
    #result{border:1px solid #e6e8ea;border-radius:8px;overflow:hidden}
    .list-head,.employee{display:grid;grid-template-columns:minmax(230px,1.3fr) minmax(150px,.8fr) minmax(190px,1fr) minmax(120px,.65fr) minmax(125px,.6fr);align-items:center;column-gap:18px}
    .list-head{min-height:42px;padding:0 16px;background:#f7f7f7;border-bottom:1px solid #e6e8ea;color:#686868;font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:.045em}
    .employee{min-height:64px;padding:10px 16px;border-bottom:1px solid #edf0f1;background:#fff}
    .employee:last-child{border-bottom:0}
    .employee:hover{background:#fffdf5}
    .name{font-size:14px;font-weight:650;color:#282828}
    .position{font-size:11px;color:#888;margin-top:3px}
    .cell{font-size:13px;color:#444;line-height:1.45}
    .cell strong{font-weight:650;color:#292929}
    .status{display:inline-block;width:max-content;font-size:11px;color:#666;background:#f1f2f3;border-radius:20px;padding:4px 9px}
    .status.active{color:#246b3d;background:#e8f5ec}
    .status.canceled{color:#a22626;background:#fbeaea}
    .check-cell{display:flex;align-items:center;justify-content:center}
    .check-cell input{width:19px;height:19px;margin:0;accent-color:#287a45;cursor:pointer}
    .check-cell input:focus{outline:2px solid #ffbc0d;outline-offset:3px}
    .actions{display:flex;justify-content:flex-end;padding:14px 0 18px}
    button{border:0;border-radius:7px;background:#ffbc0d;color:#242424;padding:11px 20px;font:600 13px Segoe UI,Arial,sans-serif;cursor:pointer}
    button:hover{background:#f0b000}
    button:disabled{opacity:.55;cursor:not-allowed}
    #calculation{margin-top:8px}
    #calculation h2{font-size:17px;margin:18px 0 10px}
    .calc-table{width:100%;border-collapse:collapse;font-size:13px}
    .calc-table th,.calc-table td{padding:11px 14px;border-bottom:1px solid #edf0f1;text-align:right;white-space:nowrap}
    .calc-table th{background:#f7f7f7;color:#686868;font-size:11px;text-transform:uppercase;letter-spacing:.04em}
    .calc-table th:first-child,.calc-table td:first-child{text-align:left}
    .calc-table tr:last-child td{border-bottom:0}
    .deduct,.restore{padding:6px 10px;background:#f0f1f2;border:1px solid #dfe2e4;font-size:12px}
    .deduct:hover,.restore:hover{background:#e4e6e8}
    .deduct:disabled,.restore:disabled{opacity:.4;cursor:not-allowed}
    .restore{margin-left:5px}
    .net-value{font-weight:700}
    .calc-summary{display:flex;flex-wrap:wrap;gap:8px;margin:0 0 12px}
    .calc-summary span{display:inline-flex;align-items:center;gap:5px;padding:8px 11px;background:#f7f7f7;border:1px solid #e8eaec;border-radius:7px;font-size:12px;color:#666}
    .calc-summary strong{font-size:13px;color:#242424}
    .empty,.loading{padding:24px;color:#777;font-size:13px}
    .error{padding:16px;color:#a22626;font-size:13px}
    [hidden]{display:none!important}
    @media(max-width:720px){
      #app{width:calc(100% - 20px);margin:10px auto;padding:16px}
      .toolbar{align-items:stretch;flex-direction:column;margin-bottom:16px;gap:14px}
      .date-wrap{width:100%}
      .list-head{display:none}
      .employee{grid-template-columns:minmax(0,1fr) auto;gap:7px 12px;padding:13px 12px}
      .name{grid-column:1/-1;font-size:14px}
      .cell{font-size:12px}
      .shift-cell:before{content:'Směna: ';color:#888}
      .break-cell{grid-column:1/2}
      .break-cell:before{content:'Pauza: ';color:#888}
      .status{grid-column:2;grid-row:2/4;align-self:center}
      .check-cell{grid-column:2;grid-row:4;justify-content:flex-end}
      .actions{justify-content:stretch}
      .actions button{width:100%}
      .calc-table{font-size:12px}
      .calc-table th,.calc-table td{padding:9px 7px}
      .check-cell:before{content:'Odsvačeno';font-size:11px;color:#888;margin-right:8px}
    }
  </style>
</head>
<body>
  <div id="waiting">Otevírám přihlášení do MyMcD…</div>
  <main id="app" hidden>
    <div class="toolbar">
      <div><h1>Směny zaměstnanců</h1><div class="subtitle">Skutečně odpracované směny a přestávky</div></div>
      <div class="date-wrap"><label for="date">Datum směn</label><input id="date" type="date" aria-label="Vyber datum"></div>
    </div>
    <div id="result" aria-live="polite"></div>
    <div class="actions"><button id="calculateButton" type="button" disabled>Vypočítat</button></div>
    <section id="calculation" aria-live="polite"></section>
  </main>
<script>
  const restaurantId = {{restaurantId}};
  const waiting = document.getElementById('waiting');
  const app = document.getElementById('app');
  const dateInput = document.getElementById('date');
  const result = document.getElementById('result');
  const calculateButton = document.getElementById('calculateButton');
  const calculation = document.getElementById('calculation');
  let isReady = false;
  let currentEmployees = [];
  let currentDate = '';
  // Checkboxy a ruční odečty existují pouze v paměti aktuálně otevřené stránky.
  // Nikam se neukládají a po novém načtení aplikace nebo dne se resetují.
  let checkedEmployeeIds = new Set();
  let hourDeductions = new Map();
  dateInput.value = new Date().toLocaleDateString('sv-SE');

  async function checkSession(){
    try {
      const response = await fetch('/auth/status', {cache:'no-store'});
      const status = await response.json();
      if(status.isLoggedIn && !isReady){
        isReady = true;
        waiting.hidden = true;
        app.hidden = false;
        // Po úspěšném přihlášení ihned načti dnešní datum.
        // Výběr data zůstává viditelný a změna data načte jiný den.
        loadShifts();
      } else if(!isReady){
        waiting.textContent = status.message || 'Čekám na přihlášení do MyMcD…';
      }
    } catch {
      if(!isReady) waiting.textContent = 'Čekám na spuštění přihlášení do MyMcD…';
    }
  }

  function formatTime(value){
    if(!value) return '—';
    const d = new Date(value);
    return Number.isNaN(d.getTime()) ? '—' : d.toLocaleTimeString('cs-CZ',{hour:'2-digit',minute:'2-digit'});
  }

  function escapeHtml(value){
    return String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  }

  async function loadShifts(){
    const date = dateInput.value;
    if(!date) return;
    result.innerHTML = '<div class="loading">Načítám směny…</div>';
    calculation.innerHTML = '';
    calculateButton.disabled = true;
    currentEmployees = [];
    currentDate = date;
    checkedEmployeeIds = new Set();
    hourDeductions = new Map();
    try {
      const response = await fetch(`/api/shifts/${restaurantId}/${date}`, {cache:'no-store'});
      const data = await response.json();
      if(!response.ok){
        const detail = data.detail || data.title || 'Nepodařilo se načíst směny.';
        result.innerHTML = `<div class="error">${escapeHtml(detail)}</div>`;
        if(response.status === 401){
          isReady = false;
          app.hidden = true;
          waiting.hidden = false;
          waiting.textContent = 'Přihlášení vypršelo. Otevírám nové přihlášení…';
        }
        return;
      }
      if(!Array.isArray(data) || data.length === 0){
        result.innerHTML = '<div class="empty">Pro tento den nejsou k dispozici žádné záznamy.</div>';
        return;
      }
      currentEmployees = data;
      calculateButton.disabled = false;
      result.innerHTML = `<div class="list-head"><div>Zaměstnanec</div><div>Směna</div><div>Přestávka</div><div>Stav</div><div>Odsvačeno</div></div>` + data.map(employee => {
        const breaks = (employee.breaks || []).map(b => `${formatTime(b.from)}–${formatTime(b.to)}`).join(', ') || '—';
        const shift = `${formatTime(employee.start)}–${formatTime(employee.end)}`;
        const status = employee.isCanceled ? 'Zrušeno' : ({Completed:'Dokončeno',InProgress:'Probíhá',NotStarted:'Nezahájeno',NotRecorded:'Bez záznamu'}[employee.status] || employee.status || 'Bez záznamu');
        const statusClass = employee.isCanceled ? 'canceled' : (employee.status === 'InProgress' ? 'active' : '');
        return `<article class="employee">
          <div class="name">${escapeHtml(employee.name)}${employee.position ? `<div class="position">Pozice ${escapeHtml(employee.position)}</div>` : ''}</div>
          <div class="cell shift-cell"><strong>${escapeHtml(shift)}</strong></div>
          <div class="cell break-cell">${escapeHtml(breaks)}</div>
          <div><span class="status ${statusClass}">${escapeHtml(status)}${employee.cancelReason ? ' · ' + escapeHtml(employee.cancelReason) : ''}</span></div>
          <div class="check-cell"><input type="checkbox" class="employee-check" data-employee-id="${escapeHtml(employee.employeeId)}" aria-label="Označit ${escapeHtml(employee.name)} jako odsvačeného" ${(employee.isCanceled || !employee.start || !employee.end) ? 'disabled' : ''}></div>
        </article>`;
      }).join('');

      // Checkboxy se drží pouze v paměti otevřené stránky; po novém načtení jsou prázdné.
      result.querySelectorAll('.employee-check').forEach(checkbox => {
        checkbox.addEventListener('change', () => {
          const employeeId = checkbox.dataset.employeeId;
          if(checkbox.checked) checkedEmployeeIds.add(employeeId);
          else checkedEmployeeIds.delete(employeeId);
          if(calculation.querySelector('.calc-table')) renderCalculation();
        });
      });
    } catch {
      result.innerHTML = '<div class="error">Chyba při komunikaci s lokální aplikací.</div>';
    }
  }

  function parseDateTime(value){
    if(!value) return null;
    const d = new Date(value);
    return Number.isNaN(d.getTime()) ? null : d;
  }

  function getMinuteOffset(dateValue, dayStartMs){
    const d = parseDateTime(dateValue);
    return d ? (d.getTime() - dayStartMs) / 60000 : null;
  }

  function formatHour(hour){
    const start = ((hour % 24) + 24) % 24;
    const end = (start + 1) % 24;
    return `${String(start).padStart(2,'0')}:00–${String(end).padStart(2,'0')}:00`;
  }

  function overlapMinutes(aStart, aEnd, bStart, bEnd){
    return Math.max(0, Math.min(aEnd, bEnd) - Math.max(aStart, bStart));
  }

  function getChecked(employee){
    return checkedEmployeeIds.has(String(employee.employeeId));
  }

  function renderCalculation(){
    if(!currentEmployees.length){
      calculation.innerHTML = '<div class="empty">Nejsou načtené žádné směny k výpočtu.</div>';
      return;
    }

    const dayStart = new Date(`${currentDate}T00:00:00`);
    if(Number.isNaN(dayStart.getTime())){
      calculation.innerHTML = '<div class="error">Nepodařilo se určit datum výpočtu.</div>';
      return;
    }
    const dayStartMs = dayStart.getTime();

    // Směny převádíme na časový rozsah vzhledem k půlnoci vybraného dne.
    // Pokud API vrátí konec se stejným datem a časem před začátkem, jde o směnu přes půlnoc.
    const shifts = currentEmployees.filter(e => !e.isCanceled).map(employee => {
      const start = getMinuteOffset(employee.start, dayStartMs);
      let end = getMinuteOffset(employee.end, dayStartMs);
      if(start === null || end === null) return null;
      if(end <= start) end += 1440;

      // Přestávky se ve výpočtu hodinového pokrytí NEODEČÍTAJÍ.
      // Zaměstnanec je součástí směny po celý interval od příchodu do odchodu,
      // včetně přestávky. Přestávky zůstávají zobrazené pouze v seznamu směn.
      return {employee, start, end, checked:getChecked(employee)};
    }).filter(Boolean);

    if(!shifts.length){
      calculation.innerHTML = '<div class="empty">Pro tento den nejsou žádné platné neuzavřené směny.</div>';
      return;
    }

    // Denní přehled má vždy pevný rozsah 06:00–00:00 (poslední řádek 23:00–00:00).
    // Směny mimo tento interval se do tabulky nezahrnují.
    const firstHour = 6;
    const lastHour = 24;
    const rows = [];

    for(let hour = firstHour; hour < lastHour; hour++){
      const hourStart = hour * 60;
      const hourEnd = hourStart + 60;
      let employeeHours = 0;
      let checkedCount = 0;

      for(const shift of shifts){
        const shiftMinutes = overlapMinutes(shift.start, shift.end, hourStart, hourEnd);
        if(shiftMinutes <= 0) continue;
        // Započítáváme celou dobu směny včetně přestávek.
        // Příchod/odchod uprostřed hodiny se stále počítá poměrnou částí.
        employeeHours += shiftMinutes / 60;
        if(shift.checked) checkedCount++;
      }

      const saved = Number(hourDeductions.get(hour) || 0);
      const savedDeduction = Number.isFinite(saved) ? Math.max(0, Math.round(saved * 2) / 2) : 0;
      rows.push({hour, employeeHours, checkedCount, checkedHalf:checkedCount / 2, savedDeduction, deduction:0});
    }

    // Společný limit za celý den: nejvýše počet zaškrtnutých zaměstnanců / 2.
    // Limit je společný pro celý den a lze jej rozdělit mezi libovolné hodinové řádky;
    // odečet v jedné hodině proto není omezen počtem checkboxů právě v této hodině.
    const totalChecked = shifts.filter(s => s.checked).length;
    const globalLimit = totalChecked / 2;
    let globalRemaining = globalLimit;
    for(const row of rows){
      const allowed = Math.min(row.savedDeduction, globalRemaining);
      row.deduction = Math.max(0, Math.floor(allowed * 2 + 0.000001) / 2);
      globalRemaining = Math.max(0, globalRemaining - row.deduction);
      if(row.deduction !== row.savedDeduction){
        if(row.deduction > 0) hourDeductions.set(row.hour, row.deduction);
        else hourDeductions.delete(row.hour);
      }
    }

    const totalDeducted = rows.reduce((sum, row) => sum + row.deduction, 0);
    const remainingGlobal = Math.max(0, globalLimit - totalDeducted);
    const numberFormat = value => value.toFixed(2).replace('.', ',');

    calculation.innerHTML = `<h2>Počet zaměstnanců podle hodin</h2>
      <div class="calc-summary">
        <span>Zaškrtnutá políčka: <strong>${totalChecked}</strong></span>
        <span>Maximální odečet za celý den: <strong>${numberFormat(globalLimit)}</strong></span>
        <span>Celkem odečteno: <strong>${numberFormat(totalDeducted)}</strong></span>
        <span>Zbývá odečíst: <strong>${numberFormat(remainingGlobal)}</strong></span>
      </div>
      <div style="overflow-x:auto;border:1px solid #e6e8ea;border-radius:8px">
        <table class="calc-table">
          <thead><tr><th>Hodina</th><th>Počet zaměstnanců</th><th>Odečteno</th><th>Po odečtení</th></tr></thead>
          <tbody>${rows.map(row => {
            // Odečty se odečítají přímo od počtu zaměstnanců v dané hodině.
            // Nejsou omezené počtem checkboxů v konkrétní hodině, pouze společným
            // denním limitem a tím, aby výsledek v hodině neklesl pod nulu.
            const remaining = Math.max(0, row.employeeHours - row.deduction);
            const canDeduct = totalDeducted + 0.5 <= globalLimit + 0.000001
              && row.deduction + 0.5 <= row.employeeHours + 0.000001;
            const canRestore = row.deduction >= 0.5;
            return `<tr>
              <td>${formatHour(row.hour)}</td>
              <td>${numberFormat(row.employeeHours)}</td>
              <td>
                <button class="deduct" type="button" data-hour="${row.hour}" ${canDeduct ? '' : 'disabled'}>− 0,5</button>
                <button class="restore" type="button" data-hour="${row.hour}" ${canRestore ? '' : 'disabled'}>+ 0,5</button>
                <span style="margin-left:7px">${numberFormat(row.deduction)}</span>
              </td>
              <td class="net-value">${numberFormat(remaining)}</td>
            </tr>`;
          }).join('')}</tbody>
        </table>
      </div>`;

    calculation.querySelectorAll('.deduct').forEach(button => {
      button.addEventListener('click', () => {
        const row = rows.find(r => r.hour === Number(button.dataset.hour));
        if(!row) return;
        const currentTotal = rows.reduce((sum, r) => sum + r.deduction, 0);
        if(currentTotal + 0.5 > globalLimit + 0.000001) return;
        hourDeductions.set(row.hour, row.deduction + 0.5);
        renderCalculation();
      });
    });

    calculation.querySelectorAll('.restore').forEach(button => {
      button.addEventListener('click', () => {
        const row = rows.find(r => r.hour === Number(button.dataset.hour));
        if(!row || row.deduction < 0.5) return;
        const nextDeduction = Math.max(0, row.deduction - 0.5);
        if(nextDeduction > 0) hourDeductions.set(row.hour, nextDeduction);
        else hourDeductions.delete(row.hour);
        renderCalculation();
      });
    });
  }

  calculateButton.addEventListener('click', renderCalculation);
  dateInput.addEventListener('change', loadShifts);
  checkSession();
  setInterval(checkSession, 1200);
</script>
</body>
</html>
""", "text/html; charset=utf-8"));

app.MapGet("/auth/status", async (MyMcDSessionService session, CancellationToken ct) =>
    Results.Ok(await session.GetStatusAsync(ct)));

app.MapGet(
    "/api/shifts/{restaurantId:int}/{date}",
    async (
        int restaurantId,
        DateOnly date,
        McDonaldsApiService service,
        CancellationToken ct) =>
    {
        try
        {
            var shifts = await service.GetDailyShiftsAsync(restaurantId, date, ct);
            return Results.Ok(shifts);
        }
        catch (MyMcDAuthenticationException ex)
        {
            return Results.Problem(
                title: "Nejsi přihlášený do MyMcD",
                detail: ex.Message,
                statusCode: StatusCodes.Status401Unauthorized);
        }
        catch (MyMcDPermissionException ex)
        {
            return Results.Problem(
                title: "Účet nemá přístup k restauraci",
                detail: ex.Message,
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (HttpRequestException ex)
        {
            return Results.Problem(
                title: "Chyba při komunikaci s MyMcD",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    });

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.Run();
