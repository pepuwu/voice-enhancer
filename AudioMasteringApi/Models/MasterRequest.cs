using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AudioMasteringApi.Models;

public class MasterRequest
{
    [FromForm(Name = "file")]
    public IFormFile File { get; set; } = default!;

    [FromForm(Name = "preset")]
    public string Preset { get; set; } = string.Empty;
}

