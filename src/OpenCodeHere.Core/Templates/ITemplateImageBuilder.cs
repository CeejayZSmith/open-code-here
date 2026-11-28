using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.Templates;

/// <summary>Builds a template's image when it ships a Dockerfile.</summary>
public interface ITemplateImageBuilder
{
    /// <summary>
    /// Builds (or reuses) the template image and returns the image to run, or <c>null</c>
    /// when the template has no Dockerfile and the stock image applies.
    /// </summary>
    Task<Result<string?>> EnsureImageAsync(Template templateToBuild, bool noCache, CancellationToken cancellationToken);
}
