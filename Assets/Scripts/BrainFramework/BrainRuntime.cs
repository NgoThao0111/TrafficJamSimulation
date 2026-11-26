using System;
using System.Collections.Generic;

namespace BrainFrameWork
{
    // Lớp quản lý các scope, cho phép tạo và truy xuất các scope dựa trên ID
    public class BrainRuntime
    {
        // Danh sách scope được quản lý bởi runtime
        private Dictionary<string, object> scopes =
            new Dictionary<string, object>(StringComparer.Ordinal);

        // Tạo một scope mới với ID và kiểu dữ liệu observation và result
        public BrainScope<TObservation, TResult> CreateScope<TObservation, TResult>(
            string scopeId)
        {
            ValidateScopeId(scopeId);

            if (scopes.ContainsKey(scopeId))
                throw new InvalidOperationException($"Scope '{scopeId}' already exists.");

            var scope = new BrainScope<TObservation, TResult>(scopeId);
            scopes.Add(scopeId, scope);
            return scope;
        }

        // Lấy một scope đã tồn tại dựa trên ID và kiểu dữ liệu observation và result
        public BrainScope<TObservation, TResult> GetScope<TObservation, TResult>(
            string scopeId)
        {
            ValidateScopeId(scopeId);

            if (!scopes.TryGetValue(scopeId, out var scope))
                throw new KeyNotFoundException($"Scope '{scopeId}' was not found.");

            if (scope is BrainScope<TObservation, TResult> typedScope)
                return typedScope;

            throw new InvalidOperationException(
                $"Scope '{scopeId}' has different observation or result types.");
        }

        private static void ValidateScopeId(string scopeId)
        {
            if (string.IsNullOrWhiteSpace(scopeId))
                throw new ArgumentException("A scope ID is required.", nameof(scopeId));
        }
    }
}