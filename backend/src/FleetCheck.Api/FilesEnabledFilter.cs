using FleetCheck.Application.Files;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FleetCheck.Api;

/// <summary>
/// With no place to keep files (<c>Files:Path</c>), the file endpoints answer 404 <c>files-disabled</c>. A resource
/// filter, so it runs before the body of an upload is read.
/// </summary>
internal sealed class FilesEnabledFilter(IFileStore store) : IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!store.IsEnabled)
        {
            throw new FilesDisabledException();
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
