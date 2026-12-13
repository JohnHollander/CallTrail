using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CallTrail.Core.Analysis;
using Microsoft.CodeAnalysis;

namespace CallTrail.Vsix.Services;

/// <summary>
/// Finds the method at the caret in Visual Studio's workspace. The search itself is in
/// <see cref="EnclosingMethodFinder"/> (Core); this only finds the document for the open file.
/// </summary>
internal static class SymbolAtCaretService
{
    /// <summary>
    /// The method containing <paramref name="position"/> in <paramref name="filePath"/>, or
    /// <see langword="null"/> when the file is not a C# document in the solution or the caret is not in a method.
    /// </summary>
    /// <remarks>
    /// Visual Studio's workspace includes unsaved changes in open files, so the result matches the editor.
    /// A file that belongs to several projects (for example multi-targeting) uses the first project by name.
    /// </remarks>
    public static async Task<IMethodSymbol?> FindAsync(
        Solution solution,
        string filePath,
        int position,
        CancellationToken cancellationToken)
    {
        var document = solution.GetDocumentIdsWithFilePath(filePath)
            .Select(solution.GetDocument)
            .Where(d => d is not null && d.Project.Language == LanguageNames.CSharp)
            .OrderBy(d => d!.Project.Name, StringComparer.Ordinal)
            .FirstOrDefault();

        return document is null
            ? null
            : await EnclosingMethodFinder.FindAsync(document, position, cancellationToken);
    }
}
