using System;
using System.Collections.Generic;
using System.Text;

namespace ApkShellext2 {
    /// <summary>Pattern boxes that accept %variable% tokens.</summary>
    [Flags]
    internal enum PatternVariablePages {
        None = 0,
        Rename = 1,
        InfoTip = 2,
        Both = Rename | InfoTip,
    }

    /// <summary>A %variable% token, its description and the boxes that expand it.</summary>
    internal sealed class PatternVariable {
        internal PatternVariable(string name, string token, string description, PatternVariablePages pages) {
            Name = name;
            Token = token;
            Description = description;
            Pages = pages;
        }

        /// <summary>Stable identifier, e.g. <c>AppName</c> (the token without the percent signs).</summary>
        internal string Name { get; private set; }

        /// <summary>The text the user types, e.g. <c>%AppName%</c>.</summary>
        internal string Token { get; private set; }

        /// <summary>One line for the tooltip and the copyable list, already localised.</summary>
        internal string Description { get; private set; }

        internal PatternVariablePages Pages { get; private set; }

        internal bool AppliesTo(PatternVariablePages page) {
            return (Pages & page) == page;
        }
    }

    /// <summary>Box text after inserting a variable, plus the caret behind it.</summary>
    internal readonly struct PatternInsertion {
        internal PatternInsertion(string text, int caretPosition) {
            Text = text;
            CaretPosition = caretPosition;
        }

        internal string Text { get; }

        internal int CaretPosition { get; }
    }

    /// <summary>Single source of %variable% lists; tests cross-check ReplaceVariables.</summary>
    internal static class RenameVariableCatalog {
        // Built per call, not cached: descriptions change when the user switches UI language
        private static PatternVariable[] BuildVariables() {
            return new PatternVariable[] {
                new PatternVariable("AppName", "%AppName%", Properties.Resources.strVarAppNameDescription, PatternVariablePages.Both),
                new PatternVariable("Package", "%Package%", Properties.Resources.strVarPackageDescription, PatternVariablePages.Both),
                new PatternVariable("Publisher", "%Publisher%", Properties.Resources.strVarPublisherDescription, PatternVariablePages.Both),
                new PatternVariable("Version", "%Version%", Properties.Resources.strVarVersionDescription, PatternVariablePages.Both),
                new PatternVariable("Revision", "%Revision%", Properties.Resources.strVarRevisionDescription, PatternVariablePages.Both),
                new PatternVariable("FileSize", "%FileSize%", Properties.Resources.strVarFileSizeDescription, PatternVariablePages.Both),
                new PatternVariable("MinSdk", "%MinSdk%", Properties.Resources.strVarMinSdkDescription, PatternVariablePages.Both),
                new PatternVariable("TargetSdk", "%TargetSdk%", Properties.Resources.strVarTargetSdkDescription, PatternVariablePages.Both),
                new PatternVariable("Packer", "%Packer%", Properties.Resources.strVarPackerDescription, PatternVariablePages.Both),
                new PatternVariable("OS", "%OS%", Properties.Resources.strVarOSDescription, PatternVariablePages.Both),
                new PatternVariable("LastModify", "%LastModify%", Properties.Resources.strVarLastModifyDescription, PatternVariablePages.Both),
                new PatternVariable("Debuggable", "%Debuggable%", Properties.Resources.strVarDebuggableDescription, PatternVariablePages.Both),
                new PatternVariable("Attribute", "%Attr(tag,attr)%", Properties.Resources.strVarAttributeDescription, PatternVariablePages.Both),
            };
        }

        /// <summary>Every variable, in the order the Settings window lists it.</summary>
        internal static IReadOnlyList<PatternVariable> Variables {
            get { return BuildVariables(); }
        }

        /// <summary>The variables a pattern box expands, in listing order.</summary>
        internal static IReadOnlyList<PatternVariable> For(PatternVariablePages page) {
            List<PatternVariable> matching = new List<PatternVariable>();
            foreach (PatternVariable variable in Variables) {
                if (variable.AppliesTo(page))
                    matching.Add(variable);
            }
            return matching;
        }

        /// <summary>The whole list as copyable "%token% - description" lines.</summary>
        internal static string Describe(PatternVariablePages page) {
            StringBuilder text = new StringBuilder();
            foreach (PatternVariable variable in For(page)) {
                text.Append(variable.Token).Append(" - ").AppendLine(variable.Description);
            }
            return text.ToString().TrimEnd();
        }

        /// <summary>Inserts a token at the caret or over the selection; offsets clamped.</summary>
        internal static PatternInsertion Insert(string text, int selectionStart, int selectionLength, string token) {
            string source = text ?? "";
            int start = selectionStart;
            if (start < 0)
                start = 0;
            if (start > source.Length)
                start = source.Length;
            int length = selectionLength;
            if (length < 0)
                length = 0;
            if (start + length > source.Length)
                length = source.Length - start;
            string insert = token ?? "";
            string result = source.Substring(0, start) + insert + source.Substring(start + length);
            return new PatternInsertion(result, start + insert.Length);
        }
    }
}
