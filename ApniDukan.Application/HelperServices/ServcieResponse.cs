using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ApniDukan.Application.ServiceResponse
{
    public class ServiceResponse<T>
    {
        public T? Data { get; set; }
        public string? Message { get; set; }
        public bool? Success { get; set; }
        public int StatusCode { get; set; }

        public static ServiceResponse<T> SuccessResponse(
            T data,
            string message,
            int statusCode = 200)
        {
            return new ServiceResponse<T>
            {
                Data = data,
                Message = message,
                Success = true,
                StatusCode = statusCode
            };
        }

        public static ServiceResponse<T> FailureResponse(
            string message,
            int statusCode = 400)
        {
            return new ServiceResponse<T>
            {
                Data = default,
                Message = message,
                Success = false,
                StatusCode = statusCode
            };
        }
    }
}
