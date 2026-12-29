using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using HAPSync.Models;

namespace HAPSync.Reports;

public static class HtmlReportGenerator
{
    public static string GenerateReport(Document doc, List<Validators.ValidationResult> results, DateTime timestamp)
    {
        var sb = new StringBuilder();
        string projectName = doc.Title ?? "Untitled";
        
        int totalErrors = results.Sum(r => r.Issues.Count(i => i.Severity == Validators.IssueSeverity.Error));
        int totalWarnings = results.Sum(r => r.Issues.Count(i => i.Severity == Validators.IssueSeverity.Warning));
        int totalInfo = results.Sum(r => r.Issues.Count(i => i.Severity == Validators.IssueSeverity.Info));
        string overallStatus = totalErrors > 0 ? "Failed" : totalWarnings > 0 ? "Warning" : "Passed";
        string statusColor = totalErrors > 0 ? "#dc3545" : totalWarnings > 0 ? "#ffc107" : "#28a745";

        sb.AppendLine($@"<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <title>HAP Pre-Processor Report - {projectName}</title>
    <style>
        body {{ font-family: sans-serif; line-height: 1.6; color: #333; padding: 20px; }}
        .header {{ background: #2c3e50; color: #fff; padding: 20px; }}
        .summary {{ display: flex; gap: 20px; margin: 20px 0; }}
        .summary-box {{ padding: 15px; border-radius: 5px; flex: 1; text-align: center; color: white; }}
        .error {{ background: #dc3545; }}
        .warning {{ background: #ffc107; color: black; }}
        .info {{ background: #17a2b8; }}
        .pass {{ background: #28a745; }}
        .section {{ margin-bottom: 30px; border: 1px solid #ddd; padding: 15px; border-radius: 5px; }}
        table {{ width: 100%; border-collapse: collapse; margin-top: 10px; }}
        th, td {{ padding: 10px; border: 1px solid #ddd; text-align: left; }}
        th {{ background: #f8f9fa; }}
    </style>
</head>
<body>
    <div class=""header"">
        <h1>HAP Pre-Processor Validation Report</h1>
        <p>Project: {EscapeHtml(projectName)}</p>
        <p>Status: <span style=""background: {statusColor}; padding: 3px 8px; border-radius: 3px; color: white;"">{overallStatus}</span></p>
    </div>
    
    <div class=""summary"">
        <div class=""summary-box error"">Errors: {totalErrors}</div>
        <div class=""summary-box warning"">Warnings: {totalWarnings}</div>
        <div class=""summary-box info"">Info: {totalInfo}</div>
    </div>");

        foreach (var result in results)
        {
            sb.AppendLine($@"
            <div class=""section"">
                <h3>{EscapeHtml(result.ValidatorName)}</h3>");
                
            if (result.Issues.Count == 0)
            {
                sb.AppendLine("<p>✓ No issues found</p>");
            }
            else
            {
                sb.AppendLine("<table><tr><th>Severity</th><th>Category</th><th>Message</th><th>Element ID</th></tr>");
                foreach (var issue in result.Issues)
                {
                    sb.AppendLine($@"<tr>
                        <td>{issue.Severity}</td>
                        <td>{EscapeHtml(issue.Category)}</td>
                        <td>{EscapeHtml(issue.Message)}</td>
                        <td>{(issue.ElementId != ElementId.InvalidElementId ? issue.ElementId.Value.ToString() : "-")}</td>
                    </tr>");
                }
                sb.AppendLine("</table>");
            }
            sb.AppendLine("</div>");
        }

        sb.AppendLine($@"
    <p style=""text-align: right; font-size: 0.9em; color: #666;"">Generated on {timestamp:F}</p>
</body>
</html>");
        return sb.ToString();
    }

    public static string SaveReport(Document doc, List<Validators.ValidationResult> results, string? outputPath = null)
    {
        var timestamp = DateTime.Now;
        string html = GenerateReport(doc, results, timestamp);
        if (string.IsNullOrEmpty(outputPath)) outputPath = GetDefaultOutputPath(doc, "Validation");
        File.WriteAllText(outputPath, html);
        return outputPath;
    }

    public static string GenerateActionsReport(Document doc, IEnumerable<ProposedAction> actions, string title, DateTime timestamp) => GenerateActionsReport(doc?.Title ?? "Untitled", actions, title, timestamp);
    public static string GenerateActionsReport(string projectName, IEnumerable<ProposedAction> actions, string title, DateTime timestamp)
    {
        var sb = new StringBuilder();
        var actionList = actions.ToList(); /*
    {
        var sb = new StringBuilder();
        string projectName = doc.Title ?? "Untitled";
        
        var actionList = actions.ToList();
        */ int approved = actionList.Count(a => a.IsApproved && a.HasExecutableAction);
        int skipped = actionList.Count - approved;

        sb.AppendLine($@"<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <title>{title} - {projectName}</title>
    <style>
        body {{ font-family: sans-serif; line-height: 1.6; color: #333; padding: 20px; }}
        .header {{ background: #2c3e50; color: #fff; padding: 20px; }}
        .summary {{ display: flex; gap: 20px; margin: 20px 0; }}
        .summary-box {{ padding: 15px; border-radius: 5px; flex: 1; text-align: center; color: white; }}
        .approved {{ background: #28a745; }}
        .skipped {{ background: #6c757d; }}
        table {{ width: 100%; border-collapse: collapse; margin-top: 10px; font-size: 0.9em; }}
        th, td {{ padding: 8px; border: 1px solid #ddd; text-align: left; }}
        th {{ background: #f8f9fa; }}
        .status-applied {{ color: #28a745; font-weight: bold; }}
        .status-skipped {{ color: #6c757d; font-style: italic; }}
    </style>
</head>
<body>
    <div class=""header"">
        <h1>{EscapeHtml(title)}</h1>
        <p>Project: {EscapeHtml(projectName)}</p>
    </div>
    
    <div class=""summary"">
        <div class=""summary-box approved"">Applied Actions: {approved}</div>
        <div class=""summary-box skipped"">Skipped Actions: {skipped}</div>
    </div>
    
    <table>
        <tr>
            <th>Status</th>
            <th>Category</th>
            <th>Element</th>
            <th>Element ID</th>
            <th>Description</th>
            <th>Old Value</th>
            <th>New Value</th>
        </tr>");

        foreach (var action in actionList)
        {
            string statusClass = action.IsApproved && action.HasExecutableAction ? "status-applied" : "status-skipped";
            string statusText = action.IsApproved && action.HasExecutableAction ? "Applied" : (action.NeedsReview ? "Needs Review" : "Skipped");
            // statusText computed above

            sb.AppendLine($@"<tr>
                <td class=""{statusClass}"">{statusText}</td>
                <td>{EscapeHtml(action.Category)}</td>
                <td>{EscapeHtml(action.ElementName)}</td>
                <td>{EscapeHtml(action.ElementIdDisplay)}</td>
                <td>{EscapeHtml(action.Description)}</td>
                <td>{EscapeHtml(action.OldValue)}</td>
                <td>{EscapeHtml(action.NewValue)}</td>
            </tr>");
        }

        sb.AppendLine($@"
    </table>
    <p style=""text-align: right; font-size: 0.9em; color: #666; margin-top: 20px;"">Generated on {timestamp:F}</p>
</body>
</html>");
        return sb.ToString();
    }

    public static string SaveActionsReport(Document doc, IEnumerable<ProposedAction> actions, string title, string? outputPath = null)
    {
        var timestamp = DateTime.Now;
        string html = GenerateActionsReport(doc, actions, title, timestamp);
        if (string.IsNullOrEmpty(outputPath)) outputPath = GetDefaultOutputPath(doc, "Actions");
        File.WriteAllText(outputPath, html);
        return outputPath;
    }

    private static string GetDefaultOutputPath(Document doc, string suffix)
    {
        var timestamp = DateTime.Now;
        string docPath = doc.PathName;
        if (string.IsNullOrEmpty(docPath))
        {
            return Path.Combine(Path.GetTempPath(), $"HAPSync_{suffix}_{timestamp:yyyyMMdd_HHmmss}.html");
        }
        string dir = Path.GetDirectoryName(docPath) ?? Path.GetTempPath();
        string name = Path.GetFileNameWithoutExtension(docPath);
        return Path.Combine(dir, $"{name}_HAPSync_{suffix}_{timestamp:yyyyMMdd_HHmmss}.html");
    }

    private static string EscapeHtml(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
    }
}
