using System.Data.SqlClient;
using Microsoft.AspNetCore.Mvc;

[Route("api/[controller]")]
[ApiController]
public class GateController : ControllerBase
{
    private readonly string _connectionString;

    public GateController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection");
    }

    [HttpPost("scan")]
    public IActionResult Scan([FromBody] string rfidTag)
    {
        using (SqlConnection connection = new SqlConnection(_connectionString))
        {
            try
            {
                connection.Open();
                // Check if the RFID tag exists and get user details
                string userQuery = "SELECT FullName, EmployeeId FROM Users WHERE EmployeeId = @RfidTag";
                SqlCommand userCommand = new SqlCommand(userQuery, connection);
                userCommand.Parameters.AddWithValue("@RfidTag", rfidTag);
                SqlDataReader userReader = userCommand.ExecuteReader();

                if (!userReader.Read())
                {
                    userReader.Close();
                    return NotFound(new { success = false, message = "RFID tag not found." });
                }

                var fullName = userReader["FullName"].ToString();
                var employeeId = userReader["EmployeeId"].ToString();
                userReader.Close();

                // Determine the access direction (IN or OUT)
                string logQuery = "SELECT TOP 1 Direction FROM AccessLogs WHERE EmployeeId = @EmployeeId ORDER BY Timestamp DESC";
                SqlCommand logCommand = new SqlCommand(logQuery, connection);
                logCommand.Parameters.AddWithValue("@EmployeeId", employeeId);
                string lastDirection = (string)logCommand.ExecuteScalar();
                string newDirection = (lastDirection == "IN") ? "OUT" : "IN";

                // Log the new access
                string insertQuery = "INSERT INTO AccessLogs (RfidTag, EmployeeId, Direction, Timestamp) VALUES (@RfidTag, @EmployeeId, @Direction, @Timestamp)";
                SqlCommand insertCommand = new SqlCommand(insertQuery, connection);
                insertCommand.Parameters.AddWithValue("@RfidTag", rfidTag);
                insertCommand.Parameters.AddWithValue("@EmployeeId", employeeId);
                insertCommand.Parameters.AddWithValue("@Direction", newDirection);
                insertCommand.Parameters.AddWithValue("@Timestamp", DateTime.Now);
                insertCommand.ExecuteNonQuery();

                var logDetails = new
                {
                    fullName = fullName,
                    employeeId = employeeId,
                    direction = newDirection,
                    timestamp = DateTime.Now
                };

                return Ok(new { success = true, userDetails = logDetails });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"An error occurred: {ex.Message}" });
            }
        }
    }

    [HttpGet("logs")]
    public IActionResult GetAccessLogs()
    {
        List<object> logs = new List<object>();
        using (SqlConnection connection = new SqlConnection(_connectionString))
        {
            string query = "SELECT l.RfidTag, l.EmployeeId, l.Direction, l.Timestamp, u.FullName FROM AccessLogs l JOIN Users u ON l.EmployeeId = u.EmployeeId ORDER BY l.Timestamp DESC";
            SqlCommand command = new SqlCommand(query, connection);

            try
            {
                connection.Open();
                SqlDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    logs.Add(new
                    {
                        rfidTag = reader["RfidTag"].ToString(),
                        employeeId = reader["EmployeeId"].ToString(),
                        direction = reader["Direction"].ToString(),
                        timestamp = reader["Timestamp"],
                        user = new { fullName = reader["FullName"].ToString() }
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"An error occurred: {ex.Message}" });
            }
        }
        return Ok(logs);
    }
}