using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Test.DTO
{
	public class WebResponse
	{
		public int? Code { set; get; }

		public string? Message { set; get; }

		public object? Data { set; get; }
	}
}
