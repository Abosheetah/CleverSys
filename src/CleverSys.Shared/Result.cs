namespace CleverSys.Shared;

public class Result
{
    public bool IsSuccess { get; set; } = true;
    public string? Error { get; set; }

    public static Result Success() => new();

    public static Result Failure(string error) => new() { IsSuccess = false, Error = error };
}

public class Result<T> : Result
{
    public T? Value { get; set; }

    public static Result<T> Success(T value) => new() { IsSuccess = true, Value = value };

    public static new Result<T> Failure(string error) => new() { IsSuccess = false, Error = error };
}