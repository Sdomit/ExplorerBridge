using System.IO;
using System.Windows.Automation;
using ExplorerBridge.Infrastructure;

namespace ExplorerBridge.Services;

public sealed class DialogPathService
{
    private static readonly string[] PreferredEditAutomationIds = ["1148", "1001"];
    private static readonly string[] PreferredCommitNames = ["Open", "Save", "Choose", "Select Folder", "Upload"];

    private readonly LogService _logService;

    public DialogPathService(LogService logService)
    {
        _logService = logService;
    }

    public bool TryNavigateActiveFileDialog(string path, out string message)
    {
        message = string.Empty;
        if (!Directory.Exists(path))
        {
            message = "Folder path not found.";
            return false;
        }

        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            message = "No supported Open or Save dialog is active.";
            return false;
        }

        try
        {
            if (!TryGetSupportedFileDialog(hwnd, out _, out var edit, out var commitButton) ||
                edit is null ||
                commitButton is null)
            {
                message = "No supported Open or Save dialog is active.";
                return false;
            }

            if (!edit.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern) ||
                pattern is not ValuePattern valuePattern)
            {
                message = "Dialog path field does not support direct value updates.";
                return false;
            }

            edit.SetFocus();
            valuePattern.SetValue(path);

            if (NativeMethods.GetForegroundWindow() != hwnd)
            {
                message = "The active dialog changed before ExplorerBridge could navigate it.";
                return false;
            }

            if (!commitButton.TryGetCurrentPattern(InvokePattern.Pattern, out var invokePattern) ||
                invokePattern is not InvokePattern buttonInvokePattern)
            {
                message = "Dialog commit button does not support direct invocation.";
                return false;
            }

            buttonInvokePattern.Invoke();
            message = $"Navigated dialog to {path}";
            return true;
        }
        catch (Exception ex)
        {
            _logService.Error("Dialog navigation failed", ex);
            message = "Could not navigate the active dialog.";
            return false;
        }
    }

    public bool HasActiveFileDialog()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        return hwnd != IntPtr.Zero && TryGetSupportedFileDialog(hwnd, out _, out _, out _);
    }

    private static AutomationElement? FindWritableEdit(AutomationElement dialog)
    {
        var edits = dialog.FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));

        foreach (var automationId in PreferredEditAutomationIds)
        {
            foreach (AutomationElement edit in edits)
            {
                if (!IsWritableValueElement(edit) ||
                    !edit.Current.AutomationId.Equals(automationId, StringComparison.Ordinal))
                {
                    continue;
                }

                return edit;
            }
        }

        foreach (AutomationElement edit in edits)
        {
            if (IsWritableValueElement(edit) &&
                edit.Current.Name.Equals("File name:", StringComparison.OrdinalIgnoreCase))
            {
                return edit;
            }
        }

        foreach (AutomationElement edit in edits)
        {
            if (IsWritableValueElement(edit))
            {
                return edit;
            }
        }

        return null;
    }

    private static AutomationElement? FindCommitButton(AutomationElement dialog)
    {
        var buttons = dialog.FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));

        foreach (AutomationElement button in buttons)
        {
            if (!button.Current.IsEnabled ||
                !button.Current.AutomationId.Equals("1", StringComparison.Ordinal) ||
                !button.TryGetCurrentPattern(InvokePattern.Pattern, out _))
            {
                continue;
            }

            return button;
        }

        foreach (var commitName in PreferredCommitNames)
        {
            foreach (AutomationElement button in buttons)
            {
                if (!button.Current.IsEnabled ||
                    !button.Current.Name.Equals(commitName, StringComparison.OrdinalIgnoreCase) ||
                    !button.TryGetCurrentPattern(InvokePattern.Pattern, out _))
                {
                    continue;
                }

                return button;
            }
        }

        var invokers = dialog.FindAll(TreeScope.Descendants, Condition.TrueCondition);
        foreach (AutomationElement element in invokers)
        {
            if (!element.Current.IsEnabled ||
                !element.TryGetCurrentPattern(InvokePattern.Pattern, out _))
            {
                continue;
            }

            if (PreferredCommitNames.Any(name =>
                    element.Current.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                return element;
            }
        }

        return null;
    }

    private static bool IsWritableValueElement(AutomationElement element)
    {
        try
        {
            return element.Current.IsEnabled &&
                   element.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern) &&
                   pattern is ValuePattern valuePattern &&
                   !valuePattern.Current.IsReadOnly;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool TryGetSupportedFileDialog(
        IntPtr hwnd,
        out AutomationElement? dialog,
        out AutomationElement? edit,
        out AutomationElement? commitButton)
    {
        dialog = null;
        edit = null;
        commitButton = null;

        var className = NativeMethods.GetWindowClassName(hwnd);
        if (!className.Equals("#32770", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            dialog = AutomationElement.FromHandle(hwnd);
            edit = FindWritableEdit(dialog);
            commitButton = FindCommitButton(dialog);
            return edit is not null && commitButton is not null;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
