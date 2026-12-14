using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ApniDukan.Application.HttpResponse
{
    public class HttpResponse<T>
    {
        public T? Data { get; set; }
        public string? Message { get; set; }
        public bool? Success { get; set; }
        public int StatusCode { get; set; }

        public static HttpResponse<T> SuccessResponse(
            T data,
            string message,
            int statusCode = 200)
        {
            return new HttpResponse<T>
            {
                Data = data,
                Message = message,
                Success = true,
                StatusCode = statusCode
            };
        }

        public static HttpResponse<T> FailureResponse(
            string message,
            int statusCode = 400)
        {
            return new HttpResponse<T>
            {
                Data = default,
                Message = message,
                Success = false,
                StatusCode = statusCode
            };
        }
    }
}
