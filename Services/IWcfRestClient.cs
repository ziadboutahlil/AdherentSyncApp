using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace OncfConnector.Models
{
    public interface IWcfRestClient
    {
        Task<TResponse> PostAsync<TRequest, TResponse>(string endpoint, TRequest request, JsonSerializerOptions options);
    }

}
