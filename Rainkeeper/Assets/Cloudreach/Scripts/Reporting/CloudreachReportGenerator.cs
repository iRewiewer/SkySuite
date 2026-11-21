using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Cloudreach
{
    public static class CloudreachReportGenerator
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Writes an idempotent session directory. The return value is the HTML report's absolute path.</summary>
        public static string Export(CloudreachSession session, string folder = null)
        {
            if (session == null || !session.IsFinalized) throw new InvalidOperationException("Only a finalized session can be exported.");
            string sessionPart = new string((session.SessionId ?? "session").Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
            if (sessionPart.Length == 0) sessionPart = "session";
            string root = Path.GetFullPath(string.IsNullOrWhiteSpace(folder) ? Path.Combine(Application.persistentDataPath, "Reports") : folder);
            string directory = Path.Combine(root, session.StartedAtUtc.ToString("yyyyMMdd_HHmmss", Invariant) + "_" + sessionPart);
            Directory.CreateDirectory(directory);
            string htmlPath = Path.Combine(directory, "report.html");
            SessionStats stats = SessionStats.From(session);
            var json = JObject.FromObject(session, JsonSerializer.Create(CloudreachSerialization.Settings));
            json["DerivedStatistics"] = JToken.FromObject(stats, JsonSerializer.Create(CloudreachSerialization.Settings));
            WriteAtomic(Path.Combine(directory, "session.json"), json.ToString(Formatting.Indented));
            WriteAtomic(Path.Combine(directory, "clouds.csv"), BuildCsv(session));
            WriteAtomic(htmlPath, BuildHtml(session, stats, directory));
            return htmlPath;
        }

        public static string BuildCsv(CloudreachSession session)
        {
            var csv = new StringBuilder();
            csv.AppendLine("CloudId,Zone,Outcome,CancellationReason,SelectionMethod,SpawnSeconds,FirstTargetSeconds,SelectedSeconds,EndSeconds,TimeToSelectionSeconds,TimeToFirstTargetSeconds,FirstTargetToSelectionSeconds,CumulativeTargetingSeconds,TargetingAttempts,WorldX,WorldY,WorldZ,LocalX,LocalY,LocalZ,DirectionX,DirectionY,DirectionZ,Scale,LifetimeSeconds,DriftSpeed,DriftDirectionX,DriftDirectionY,DriftDirectionZ,VisualSpawnSeconds,ApproachDurationSeconds,ApproachStartLocalX,ApproachStartLocalY,ApproachStartLocalZ,FlightEndLocalX,FlightEndLocalY,FlightEndLocalZ,FlightDurationSeconds,DepartureEndLocalX,DepartureEndLocalY,DepartureEndLocalZ,DepartureDurationSeconds");
            foreach (CloudResult c in session.CloudResults)
            {
                object[] values = {
                    c.CloudId,c.Zone,c.Outcome,c.CancellationReason,c.SelectionMethod,c.SpawnTimestamp,c.FirstTargetTimestamp,
                    c.SelectedTimestamp,c.EndTimestamp,c.TimeToSelection,c.TimeToFirstTarget,c.FirstTargetToSelection,
                    c.CumulativeTargetingTime,c.TargetingAttempts,c.SpawnWorldPosition.x,c.SpawnWorldPosition.y,c.SpawnWorldPosition.z,
                    c.SpawnLocalPosition.x,c.SpawnLocalPosition.y,c.SpawnLocalPosition.z,c.RelativeDirection.x,c.RelativeDirection.y,
                    c.RelativeDirection.z,c.Scale,c.Lifetime,c.DriftSpeed,c.DriftDirection.x,c.DriftDirection.y,c.DriftDirection.z,
                    c.VisualSpawnTimestamp,c.ApproachDuration,c.ApproachStartLocalPosition.x,c.ApproachStartLocalPosition.y,c.ApproachStartLocalPosition.z,
                    c.FlightEndLocalPosition.x,c.FlightEndLocalPosition.y,c.FlightEndLocalPosition.z,c.FlightDuration,
                    c.DepartureEndLocalPosition.x,c.DepartureEndLocalPosition.y,c.DepartureEndLocalPosition.z,c.DepartureDuration
                };
                csv.AppendLine(string.Join(",", values.Select(Csv)));
            }
            return csv.ToString();
        }

        public static string BuildHtml(CloudreachSession session, SessionStats stats = null, string directory = null)
        {
            stats = stats ?? SessionStats.From(session);
            var s = session.ResolvedSettings;
            var h = new StringBuilder();
            h.Append("<!doctype html><html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>Cloudreach Session Report</title><style>");
            h.Append("*{box-sizing:border-box}body{margin:0;background:#eef3f2;color:#203735;font:15px/1.55 system-ui,-apple-system,Segoe UI,sans-serif}main{max-width:1160px;margin:32px auto;padding:0 24px 48px}header{background:#183e3b;color:#f4fffa;border-radius:24px;padding:36px 40px}h1{font-size:34px;line-height:1.12;margin:10px 0 12px;font-weight:650;letter-spacing:-1px}h2{font-size:21px;letter-spacing:-.35px;margin:0 0 14px}h3{font-size:15px;margin:18px 0 8px}.eyebrow{text-transform:uppercase;font-size:11px;letter-spacing:2.6px;opacity:.8}.muted{color:#627471}.header-meta{color:#cbe0d9}.grid{display:grid;grid-template-columns:repeat(4,1fr);gap:14px;margin:22px 0}.card,section{background:#fff;border:1px solid #dbe5e1;border-radius:16px;padding:22px}.card strong{display:block;font-size:34px;font-weight:600;letter-spacing:-1px}.card span{font-size:12px;color:#61746f}section{margin-top:18px}p{margin:8px 0}.detail-grid{display:grid;grid-template-columns:1fr 1fr;gap:12px 32px}.detail-grid p{margin:5px 0}.detail-grid b{display:inline-block;min-width:145px;font-weight:600}.table-wrap{overflow:auto}table{border-collapse:collapse;width:100%;font-size:13px;text-align:left}th{font-size:11px;text-transform:uppercase;letter-spacing:.7px;color:#5b716c;font-weight:650;padding:11px 10px;border-bottom:2px solid #dbe5e1}td{padding:11px 10px;border-bottom:1px solid #e8efec;white-space:nowrap}tbody tr:last-child td{border:0}.num{text-align:right;font-variant-numeric:tabular-nums}.pill{display:inline-block;border-radius:99px;padding:3px 9px;font-size:11px;font-weight:600;background:#edf3f1}.Selected{background:#dbf1e7;color:#256d50}.Expired{background:#fbefdc;color:#85642c}.Cancelled{background:#e9edf4;color:#526482}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#f4f7f6;padding:18px;border-radius:10px;font-size:12px}a{color:#256b5c}footer{margin-top:24px;font-size:12px;color:#647873}.small{font-size:12px}.bar{display:flex;height:8px;overflow:hidden;border-radius:9px;background:#edf2f0;margin-top:14px}.bar i{display:block;background:#82c8aa}.bar i.expired{background:#e4c491}.bar i.cancelled{background:#b8c4d7}summary{cursor:pointer;font-weight:600}@media(max-width:720px){main{padding:0 12px;margin-top:12px}header{padding:26px}.grid{grid-template-columns:repeat(2,1fr)}.detail-grid{grid-template-columns:1fr}h1{font-size:28px}section{padding:16px}}@media print{body{background:white}main{max-width:none;margin:0;padding:0}header{border-radius:0}section,.card{break-inside:avoid}a{color:inherit}details{display:block}pre{font-size:9px}.grid{gap:8px}}");
            h.Append("</style></head><body><main><header><div class='eyebrow'>Cloudreach · Session record</div><h1>Cloudreach Session Report</h1>");
            h.Append("<div class='header-meta'>").Append(E(s.PostureName)).Append(" / ").Append(E(s.DifficultyName));
            h.Append(" · ").Append(E(session.StartedAtUtc.ToString("dd MMM yyyy · HH:mm:ss 'UTC'", Invariant))).Append("</div></header><div class='grid'>");
            Card(h, "Selected", stats.SelectedCount.ToString(Invariant), "valid target selections");
            Card(h, "Expired", stats.ExpiredCount.ToString(Invariant), "targets whose lifetime ended");
            Card(h, "Cancelled", stats.CancelledCount.ToString(Invariant), "excluded from accuracy");
            Card(h, "Accuracy", N(stats.AccuracyPercent) + (stats.AccuracyPercent.HasValue ? "%" : ""), "selected ÷ (selected + expired)");
            h.Append("</div><section><h2>Session details</h2><div class='detail-grid'>");
            Detail(h, "Session", session.SessionId); Detail(h, "Input source", session.InputSource);
            Detail(h, "Participant", string.IsNullOrWhiteSpace(session.ParticipantId) ? "Not supplied" : session.ParticipantId);
            Detail(h, "End reason", session.EndReason);
            Detail(h, "Elapsed / configured", N(session.ActualElapsedDuration) + " / " + N(session.ConfiguredDuration) + " s");
            Detail(h, "Total spawned", stats.TotalSpawned.ToString(Invariant));
            Detail(h, "Accuracy denominator", (stats.SelectedCount + stats.ExpiredCount).ToString(Invariant) + " selected or expired targets");
            Detail(h, "Total targeting", N(stats.TotalTargetingTime) + " s");
            h.Append("</div><div class='bar' aria-hidden='true'>");
            int total = Math.Max(1, stats.TotalSpawned);
            h.Append("<i style='width:").Append((100.0 * stats.SelectedCount / total).ToString("0.###", Invariant)).Append("%'></i>");
            h.Append("<i class='expired' style='width:").Append((100.0 * stats.ExpiredCount / total).ToString("0.###", Invariant)).Append("%'></i>");
            h.Append("<i class='cancelled' style='width:").Append((100.0 * stats.CancelledCount / total).ToString("0.###", Invariant)).Append("%'></i></div></section>");
            h.Append("<section><h2>Observed task timings</h2><p class='muted'>Time to selection is measured from entry into the selectable exercise area to selection; the distant visual approach is excluded. These task measurements include pointing, reacquisition and any dwell threshold.</p><div class='table-wrap'><table><thead><tr><th>Population</th><th class='num'>Observations</th><th class='num'>Mean (s)</th><th class='num'>Minimum (s)</th><th class='num'>Maximum (s)</th></tr></thead><tbody>");
            TimingRow(h, "All selected targets · time to selection", stats.SelectionTiming);
            TimingRow(h, "Trigger selections · time to selection", stats.TriggerTiming);
            TimingRow(h, "Dwell selections · time to selection", stats.DwellTiming);
            TimingRow(h, "All acquired targets, any outcome · time to first target", stats.AcquisitionTiming);
            h.Append("</tbody></table></div><p class='small muted'>Configured input: ").Append(E(s.SelectionMode.ToString()));
            h.Append(". Dwell threshold: ").Append(N(s.DwellDuration)).Append(" s. Maximum simultaneous targets: ").Append(s.MaxActiveTargets);
            h.Append(". A missing measurement is shown as N/A.</p></section>");
            h.Append("<section><h2>Outcomes by zone</h2><div class='table-wrap'><table><thead><tr><th>Calibrated zone</th><th class='num'>Spawned</th><th class='num'>Selected</th><th class='num'>Expired</th><th class='num'>Cancelled</th><th class='num'>Accuracy</th></tr></thead><tbody>");
            foreach (var pair in stats.ByZone)
            {
                var zone = pair.Value;
                h.Append("<tr><td>").Append(E(pair.Key.ToString())).Append("</td>");
                Cell(h, zone.TotalSpawned); Cell(h, zone.SelectedCount); Cell(h, zone.ExpiredCount); Cell(h, zone.CancelledCount);
                Cell(h, N(zone.AccuracyPercent) + (zone.AccuracyPercent.HasValue ? "%" : "")); h.Append("</tr>");
            }
            h.Append("</tbody></table></div><p class='small muted'>Zone directions refer to the frozen calibrated view. Cancelled targets do not enter zone accuracy.</p></section>");
            h.Append("<section><h2>Per-cloud observations</h2><div class='table-wrap'><table><thead><tr><th>Cloud</th><th>Zone</th><th>Outcome</th><th>Method</th><th class='num'>Selection (s)</th><th class='num'>First target (s)</th><th class='num'>After first (s)</th><th class='num'>Targeting (s)</th><th class='num'>Attempts</th></tr></thead><tbody>");
            foreach (var c in session.CloudResults)
            {
                h.Append("<tr><td title='").Append(E(c.CloudId)).Append("'>").Append(E(ShortId(c.CloudId))).Append("</td><td>").Append(E(c.Zone.ToString()));
                h.Append("</td><td><span class='pill ").Append(c.Outcome).Append("' title='").Append(E(c.CancellationReason)).Append("'>").Append(c.Outcome);
                h.Append("</span></td><td>").Append(E(c.SelectionMethod?.ToString() ?? "—")).Append("</td>");
                Cell(h, N(c.TimeToSelection)); Cell(h, N(c.TimeToFirstTarget)); Cell(h, N(c.FirstTargetToSelection));
                Cell(h, N(c.CumulativeTargetingTime)); Cell(h, c.TargetingAttempts); h.Append("</tr>");
            }
            if (session.CloudResults.Count == 0) h.Append("<tr><td colspan='9'>No targets were spawned.</td></tr>");
            h.Append("</tbody></table></div></section><section><h2>Settings actually used</h2><div class='detail-grid'>");
            Detail(h, "Horizontal range", N(s.HorizontalMin) + " to " + N(s.HorizontalMax) + "°");
            Detail(h, "Vertical range", N(s.VerticalMin) + " to " + N(s.VerticalMax) + "°");
            Detail(h, "Distance range", N(s.DistanceMin) + " to " + N(s.DistanceMax) + " m");
            Detail(h, "Target scale", N(s.TargetScale)); Detail(h, "Lifetime", N(s.TargetLifetime) + " s");
            Detail(h, "Arrival interval", N(s.SpawnDelay) + " s");
            h.Append("</div><p class='small muted'>Per-cloud sampled positions, scale, lifetime and movement values are in the CSV and JSON.</p>");
            if (s.Adjustments != null && s.Adjustments.Count > 0)
                h.Append("<p>Configuration adjustments: ").Append(E(string.Join("; ", s.Adjustments))).Append("</p>");
            h.Append("<details><summary>Calibration and complete resolved configuration</summary><pre>");
            h.Append(E(CloudreachSerialization.ToJson(new { session.Calibration, ResolvedSettings = s }))).Append("</pre></details></section>");
            h.Append("<section><h2>Raw telemetry and files</h2><div class='detail-grid'>");
            Detail(h, "Pose samples", session.PoseSamples.Count.ToString(Invariant));
            Detail(h, "Requested frequency", N(session.Telemetry.RequestedHz) + " Hz");
            Detail(h, "Dropped pose samples", session.Telemetry.DroppedSamples.ToString(Invariant));
            Detail(h, "Events / dropped", session.SessionEvents.Count + " / " + session.Telemetry.DroppedEvents);
            Detail(h, "Availability", session.Telemetry.PoseAvailability); Detail(h, "Coordinates", session.Telemetry.CoordinateFrame);
            h.Append("</div><p><a href='session.json'>Session JSON, including raw pose samples and events</a> · <a href='clouds.csv'>Per-cloud CSV</a></p>");
            h.Append("<p class='small muted'>Report folder: ").Append(E(directory ?? "Provided at export")).Append("</p>");
            h.Append("<details><summary>Runtime and build information</summary><pre>").Append(E(CloudreachSerialization.ToJson(session.RuntimeAndBuildInfo))).Append("</pre></details></section>");
            h.Append("<footer>Cloudreach university MVP · Descriptive task observations, not a clinical assessment. Generated locally from the finalized session record.</footer></main></body></html>");
            return h.ToString();
        }

        private static void WriteAtomic(string path, string content)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }
        private static string N(double? value) => value.HasValue ? value.Value.ToString("0.##", Invariant) : "N/A";
        private static string E(string text) => WebUtility.HtmlEncode(text ?? "");
        private static string ShortId(string id) => id == null ? "" : id.Length > 12 ? id.Substring(0, 12) : id;
        private static string Csv(object value)
        {
            if (value == null) return "";
            string text = value is IFormattable formattable ? formattable.ToString(null, Invariant) : value.ToString();
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }
        private static void Card(StringBuilder h, string label, string value, string description)
        {
            h.Append("<div class='card'><span>").Append(E(label)).Append("</span><strong>").Append(E(value));
            h.Append("</strong><span>").Append(E(description)).Append("</span></div>");
        }
        private static void Detail(StringBuilder h, string label, string value) => h.Append("<p><b>").Append(E(label)).Append("</b> ").Append(E(value)).Append("</p>");
        private static void Cell(StringBuilder h, object value) => h.Append("<td class='num'>").Append(E(Convert.ToString(value, Invariant))).Append("</td>");
        private static void TimingRow(StringBuilder h, string population, TimingSummary summary)
        {
            h.Append("<tr><td>").Append(E(population)).Append("</td>"); Cell(h, summary.Count); Cell(h, N(summary.Mean));
            Cell(h, N(summary.Minimum)); Cell(h, N(summary.Maximum)); h.Append("</tr>");
        }
    }
}
