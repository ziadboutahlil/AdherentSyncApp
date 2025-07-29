using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OncfConnector.Models
{
    public interface IWcfRestClientSnapshot
    {
        Task<TResponse> PostAsync<TRequest, TResponse>(string endpoint, TRequest request);
    }

}
