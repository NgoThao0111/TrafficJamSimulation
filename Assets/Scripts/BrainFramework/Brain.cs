using System;
using UnityEngine;

namespace BrainFrameWork
{
    // Lớp đại diện cho các mô hình có thể ra quyết định dựa trên dữ liệu
    // TObservation là kiểu dữ liệu đầu vào của brain
    // TResult là kiểu dữ liệu brain trả về
    public class Brain<TObservation, TResult>
    {
        // Khai báo hàm xử lý thực tế của brain, đại diện cho brain
        private Func<TObservation, TResult> evaluate;

        public string Id { get; }

        public Brain(string id, Func<TObservation, TResult> evaluate)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A brain ID is required.", nameof(id));

            Id = id;
            this.evaluate = evaluate ?? throw new ArgumentNullException(nameof(evaluate));
            Debug.Log($"[Brain] New brain created with ID: {Id}, evaluate function: {evaluate}");
        }

        // Hàm gọi đến hàm xử lý thực tế của brain
        public TResult Evaluate(TObservation observation)
        {
            return evaluate(observation);
        }
    }

    internal static class BrainTrace
    {
        [System.Diagnostics.Conditional("BRAINFRAMEWORK_TRACE")]
        internal static void Log(string message)
        {
            Debug.Log(message);
        }
    }
}