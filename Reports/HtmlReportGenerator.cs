using System.IO;
using System.Text;
using Autodesk.Revit.DB;

namespace HAPSync.Reports;

/// <summary>
/// Generates HTML validation reports for HAP Pre-Processor results.
/// </summary>
public static class HtmlReportGenerator
{
    /// <summary>
    /// Generates an HTML report from validation results.
    /// </summary>
    public static string GenerateReport(
        Document doc,
        List<Validators.ValidationResult> results,
        DateTime timestamp)
    {
        var sb = new StringBuilder();

        // Document info
        string projectName = doc.Title ?? "Untitled";
        string projectNumber = doc.ProjectInformation?.Number ?? "-";
        string projectAddress = doc.ProjectInformation?.Address ?? "-";

        // Calculate totals
        int totalErrors = results.Sum(r => r.Issues.Count(i => i.Severity == Validators.IssueSeverity.Error));
        int totalWarnings = results.Sum(r => r.Issues.Count(i => i.Severity == Validators.IssueSeverity.Warning));
        int totalInfo = results.Sum(r => r.Issues.Count(i => i.Severity == Validators.IssueSeverity.Info));
        int totalIssues = totalErrors + totalWarnings + totalInfo;

        string overallStatus = totalErrors > 0 ? "Failed" : totalWarnings > 0 ? "Warning" : "Passed";
        string statusColor = totalErrors > 0 ? "#dc3545" : totalWarnings > 0 ? "#ffc107" : "#28a745";
        string statusTextColor = totalWarnings > 0 && totalErrors == 0 ? "#000" : "#fff";

        sb.AppendLine($@"<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>HAP Pre-Processor Report - {projectName}</title>
    <style>
        :root {{
            --primary-color: #2c3e50;
            --success-color: #28a745;
            --warning-color: #ffc107;
            --error-color: #dc3545;
            --info-color: #17a2b8;
            --border-color: #dee2e6;
            --bg-light: #f8f9fa;
        }}
        
        * {{
            box-sizing: border-box;
            margin: 0;
            padding: 0;
        }}
        
        body {{
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Oxygen, Ubuntu, sans-serif;
            line-height: 1.6;
            color: #333;
            background: var(--bg-light);
            padding: 20px;
        }}
        
        .container {{
            max-width: 1200px;
            margin: 0 auto;
            background: #fff;
            border-radius: 8px;
            box-shadow: 0 2px 10px rgba(0,0,0,0.1);
            overflow: hidden;
        }}
        
        .header {{
            background: var(--primary-color);
            color: #fff;
            padding: 30px;
        }}
        
        .header h1 {{
            font-size: 24px;
            margin-bottom: 10px;
        }}
        
        .header .subtitle {{
            opacity: 0.8;
            font-size: 14px;
        }}
        
        .project-info {{
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
            gap: 20px;
            padding: 20px 30px;
            background: #fff;
            border-bottom: 1px solid var(--border-color);
        }}
        
        .project-info-item {{
            display: flex;
            flex-direction: column;
        }}
        
        .project-info-item .label {{
            font-size: 12px;
            color: #666;
            text-transform: uppercase;
            letter-spacing: 0.5px;
        }}
        
        .project-info-item .value {{
            font-size: 16px;
            font-weight: 600;
            color: var(--primary-color);
        }}
        
        .summary {{
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
            gap: 15px;
            padding: 20px 30px;
            background: var(--bg-light);
        }}
        
        .summary-card {{
            background: #fff;
            border-radius: 8px;
            padding: 20px;
            text-align: center;
            border: 1px solid var(--border-color);
        }}
        
        .summary-card.status {{
            background: {statusColor};
            color: {statusTextColor};
            border: none;
        }}
        
        .summary-card .number {{
            font-size: 36px;
            font-weight: 700;
            line-height: 1;
        }}
        
        .summary-card .label {{
            font-size: 12px;
            text-transform: uppercase;
            letter-spacing: 0.5px;
            margin-top: 5px;
        }}
        
        .summary-card.errors .number {{ color: var(--error-color); }}
        .summary-card.warnings .number {{ color: var(--warning-color); }}
        .summary-card.info .number {{ color: var(--info-color); }}
        
        .validators {{
            padding: 30px;
        }}
        
        .validator {{
            margin-bottom: 25px;
            border: 1px solid var(--border-color);
            border-radius: 8px;
            overflow: hidden;
        }}
        
        .validator-header {{
            display: flex;
            justify-content: space-between;
            align-items: center;
            padding: 15px 20px;
            background: var(--bg-light);
            border-bottom: 1px solid var(--border-color);
        }}
        
        .validator-header h3 {{
            font-size: 16px;
            font-weight: 600;
        }}
        
        .validator-status {{
            padding: 4px 12px;
            border-radius: 20px;
            font-size: 12px;
            font-weight: 600;
            text-transform: uppercase;
        }}
        
        .validator-status.passed {{ background: var(--success-color); color: #fff; }}
        .validator-status.warning {{ background: var(--warning-color); color: #000; }}
        .validator-status.failed {{ background: var(--error-color); color: #fff; }}
        
        .issues {{
            padding: 0;
            list-style: none;
        }}
        
        .issues.empty {{
            padding: 20px;
            text-align: center;
            color: #666;
        }}
        
        .issue {{
            display: flex;
            align-items: flex-start;
            padding: 12px 20px;
            border-bottom: 1px solid var(--border-color);
        }}
        
        .issue:last-child {{
            border-bottom: none;
        }}
        
        .issue-severity {{
            flex-shrink: 0;
            width: 70px;
            padding: 2px 8px;
            border-radius: 4px;
            font-size: 11px;
            font-weight: 600;
            text-transform: uppercase;
            text-align: center;
            margin-right: 15px;
        }}
        
        .issue-severity.error {{ background: #fce4e4; color: var(--error-color); }}
        .issue-severity.warning {{ background: #fff8e1; color: #856404; }}
        .issue-severity.info {{ background: #e3f2fd; color: #0277bd; }}
        
        .issue-content {{
            flex: 1;
        }}
        
        .issue-message {{
            font-size: 14px;
            margin-bottom: 4px;
        }}
        
        .issue-meta {{
            font-size: 12px;
            color: #666;
        }}
        
        .issue-meta span {{
            margin-right: 15px;
        }}
        
        .footer {{
            text-align: center;
            padding: 20px;
            background: var(--bg-light);
            border-top: 1px solid var(--border-color);
            font-size: 12px;
            color: #666;
        }}
        
        @media print {{
            body {{
                background: #fff;
                padding: 0;
            }}
            .container {{
                box-shadow: none;
            }}
            .validator {{
                break-inside: avoid;
            }}
        }}
    </style>
</head>
<body>
    <div class=""container"">
        <div class=""header"">
            <h1>HAP Pre-Processor Validation Report</h1>
            <div class=""subtitle"">Generated by HAPSync for Revit</div>
        </div>
        
        <div class=""project-info"">
            <div class=""project-info-item"">
                <span class=""label"">Project Name</span>
                <span class=""value"">{EscapeHtml(projectName)}</span>
            </div>
            <div class=""project-info-item"">
                <span class=""label"">Project Number</span>
                <span class=""value"">{EscapeHtml(projectNumber)}</span>
            </div>
            <div class=""project-info-item"">
                <span class=""label"">Report Date</span>
                <span class=""value"">{timestamp:yyyy-MM-dd HH:mm}</span>
            </div>
            <div class=""project-info-item"">
                <span class=""label"">Address</span>
                <span class=""value"">{EscapeHtml(projectAddress)}</span>
            </div>
        </div>
        
        <div class=""summary"">
            <div class=""summary-card status"">
                <div class=""number"">{overallStatus}</div>
                <div class=""label"">Overall Status</div>
            </div>
            <div class=""summary-card errors"">
                <div class=""number"">{totalErrors}</div>
                <div class=""label"">Errors</div>
            </div>
            <div class=""summary-card warnings"">
                <div class=""number"">{totalWarnings}</div>
                <div class=""label"">Warnings</div>
            </div>
            <div class=""summary-card info"">
                <div class=""number"">{totalInfo}</div>
                <div class=""label"">Info</div>
            </div>
        </div>
        
        <div class=""validators"">");

        // Generate validator sections
        foreach (var result in results)
        {
            string validatorStatus = result.Status.ToString().ToLower();
            
            sb.AppendLine($@"
            <div class=""validator"">
                <div class=""validator-header"">
                    <h3>{EscapeHtml(result.ValidatorName)}</h3>
                    <span class=""validator-status {validatorStatus}"">{result.Status}</span>
                </div>");

            if (result.Issues.Count == 0)
            {
                sb.AppendLine(@"
                <div class=""issues empty"">
                    ✓ No issues found
                </div>");
            }
            else
            {
                sb.AppendLine(@"
                <ul class=""issues"">");

                foreach (var issue in result.Issues)
                {
                    string severityClass = issue.Severity.ToString().ToLower();
                    string elementInfo = issue.ElementId != ElementId.InvalidElementId
                        ? $"<span>Element ID: {issue.ElementId.Value}</span>"
                        : "";
                    string categoryInfo = !string.IsNullOrEmpty(issue.Category)
                        ? $"<span>Category: {EscapeHtml(issue.Category)}</span>"
                        : "";

                    sb.AppendLine($@"
                    <li class=""issue"">
                        <span class=""issue-severity {severityClass}"">{issue.Severity}</span>
                        <div class=""issue-content"">
                            <div class=""issue-message"">{EscapeHtml(issue.Message)}</div>
                            <div class=""issue-meta"">{categoryInfo}{elementInfo}</div>
                        </div>
                    </li>");
                }

                sb.AppendLine(@"
                </ul>");
            }

            sb.AppendLine(@"
            </div>");
        }

        sb.AppendLine($@"
        </div>
        
        <div class=""footer"">
            HAPSync Pre-Processor v1.0 | Report generated on {timestamp:F}
        </div>
    </div>
</body>
</html>");

        return sb.ToString();
    }

    /// <summary>
    /// Generates and saves the HTML report to a file.
    /// </summary>
    public static string SaveReport(
        Document doc,
        List<Validators.ValidationResult> results,
        string? outputPath = null)
    {
        var timestamp = DateTime.Now;
        string html = GenerateReport(doc, results, timestamp);

        // Default path: same folder as the Revit file
        if (string.IsNullOrEmpty(outputPath))
        {
            string docPath = doc.PathName;
            if (string.IsNullOrEmpty(docPath))
            {
                // Document not saved - use temp folder
                docPath = Path.Combine(
                    Path.GetTempPath(),
                    $"HAPSync_Report_{timestamp:yyyyMMdd_HHmmss}.html");
            }
            else
            {
                string dir = Path.GetDirectoryName(docPath) ?? Path.GetTempPath();
                string name = Path.GetFileNameWithoutExtension(docPath);
                docPath = Path.Combine(dir, $"{name}_HAPSync_Report_{timestamp:yyyyMMdd_HHmmss}.html");
            }
            outputPath = docPath;
        }

        File.WriteAllText(outputPath, html);
        return outputPath;
    }

    private static string EscapeHtml(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";

        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
    }
}
