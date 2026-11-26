using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrainFrameWork
{
    // Lớp quản lý danh sách các brain và điều phối các bước ra quyết định
    public class BrainScope<TObservation, TResult>
    {
        
        // Danh sách các brain
        private Dictionary<string, Brain<TObservation, TResult>> brains =
            new Dictionary<string, Brain<TObservation, TResult>>(StringComparer.Ordinal);
        private List<string> brainIds = new List<string>();

        // Danh sách các brain mà selector được chọn
        private IReadOnlyList<string> registeredIds;

        // Hàm chọn brain từ dữ liệu đầu vào của brain
        private Func<TObservation, IReadOnlyList<string>, string> selector;

        // Đếm xem đây là bước ra quyết định thứ mấy của scope 
        private long stepNumber;

        // Cho biết scope có đang chạy 1 bước không, ngăn chạy 2 step lồng nhau
        private bool stepping;

        public string Id { get; }

        public BrainScope(string id)
        {
            Id = id;
            registeredIds = brainIds.AsReadOnly();
        }

        // Tạo 1 brain và đăng kí brain đó vào trong scope
        public void RegisterBrain(string brainId, Func<TObservation, TResult> evaluate)
        {
            EnsureIdle();

            var brain = new Brain<TObservation, TResult>(brainId, evaluate);

            if (brains.ContainsKey(brain.Id))
                throw new InvalidOperationException(
                    $"Brain '{brain.Id}' is already registered in scope '{Id}'.");

            brains.Add(brain.Id, brain);
            brainIds.Add(brain.Id);
        }

        // Đăng kí hàm chọn brain từ dữ liệu đầu vào của brain
        // Hàm selector nhận vào observation và danh sách brainId đã đăng kí, trả về brainId được chọn
        public void RegisterSelector(Func<TObservation, IReadOnlyList<string>, string> select)
        {
            EnsureIdle(); // Không cho phép thay đổi selector khi scope đang chạy
            selector = select ?? throw new ArgumentNullException(nameof(select));
        }

        // Hàm chạy 1 bước ra quyết định, dùng cùng 1 loại observation cho cả selector và brain
        // Trong trường hợp selector và brain đều cần cùng 1 loại observation (ví dụ: snapshot), có thể dùng hàm Step để tiện lợi hơn.
        public BrainReport<TResult> Step(TObservation observation, long? knowledgeVersion = null)
        {
            return RunStep(observation, observation, knowledgeVersion);
        }

        // Hàm chạy 1 bước ra quyết định, dùng 2 loại observation khác nhau cho selector và brain
        // Dùng trong trường hợp selector cần dữ liệu khác với brain, ví dụ: selector cần snapshot để chọn brain, nhưng brain cần dữ liệu khác để ra quyết định.
        // Khi chạy, hàm sẽ tăng stepNumber, gọi selector để chọn brain, gọi brain để ra quyết định, và trả về BrainReport lưu lại thông tin của bước ra quyết định.
        public BrainReport<TResult> RunStep(TObservation selectorObservation, TObservation brainObservation, long? knowledgeVersion)
        {
            EnsureIdle();

            if (brainIds.Count == 0)
                throw new InvalidOperationException($"Scope '{Id}' has no registered brains.");

            if (selector == null && brainIds.Count > 1)
                throw new InvalidOperationException(
                    $"Scope '{Id}' needs a selector because it has multiple brains.");

            stepping = true;

            try
            {
                // Nếu muốn lấy thông tin từ snapshot (snapshotId và các truy vấn đã đọc) và có thông tin snapshot trong report, observation phải là BrainContext.
                // observation vẫn có thể là bất kì kiểu dữ liệu nào khác, nhưng sẽ không có thông tin snapshot trong report.
                var selectorContext = (object)selectorObservation as BrainContext;
                var brainContext = (object)brainObservation as BrainContext;

                long currentStep = checked(++stepNumber);

                // Gọi selector để chọn brain
                string selectedId;
                try
                {
                    // Nếu không có selector, chọn brain đầu tiên trong danh sách brainIds
                    selectedId = selector == null ? brainIds[0] : selector(selectorObservation, registeredIds);
                }
                finally
                {
                    // Đóng selectorContext sau khi selector đã chạy xong, không cho phép đọc dữ liệu từ snapshot nữa
                    selectorContext?.Close();
                }

                // Sao chép danh sách các truy vấn đã đọc từ selectorContext để lưu vào report, nếu không có selectorContext thì trả về danh sách rỗng
                var selectorReads = selectorContext?.CopyReads() ?? Array.Empty<string>();

                // Nếu selector không chọn brain nào, trả về report với hasResult = false và result = default(TResult) (ví dụ nếu TResult là int thì result = 0, nếu TResult là string thì result = null)
                if (selectedId == null)
                {
                    return new BrainReport<TResult>(
                        Id, currentStep, null, false, default(TResult),
                        brainContext?.SnapshotId, null, selectorReads, Array.Empty<string>());
                }

                // Nếu selector chọn brain không có trong danh sách brainIds thì lỗi
                if (!brains.TryGetValue(selectedId, out var brain))
                    throw new InvalidOperationException(
                        $"Selector chose unregistered brain '{selectedId}' in scope '{Id}'.");

                TResult result;
                try
                {
                    result = brain.Evaluate(brainObservation);
                }
                finally
                {
                    brainContext?.Close();
                }

                return new BrainReport<TResult>(
                    Id, currentStep, selectedId, true, result,
                    brainContext?.SnapshotId, knowledgeVersion, selectorReads,
                    brainContext?.CopyReads() ?? Array.Empty<string>());
            }
            finally
            {
                stepping = false;
            }
        }

        private void EnsureIdle()
        {
            if (stepping)
                throw new InvalidOperationException($"Scope '{Id}' is already running.");
        }
    }

    
    // Lớp bổ sung hàm StepSnapshot cho BrainScope
    // Dùng khi muốn TObservation là BrainContext, để scope lấy thông tin từ snapshot (snapshotId và các truy vấn đã đọc) mỗi bước và có thông tin snapshot trong report.
    // Hàm sẽ tạo 2 BrainContext từ snapshot, 1 cho selector và 1 cho brain, và gọi RunStep với 2 BrainContext này.
    // Tách riêng để đảm bảo tính generic của BrainScope, không bắt buộc TObservation phải là BrainContext.
    public static class BrainSnapshotExtensions
    {
        public static BrainReport<TResult> StepSnapshot<TResult>(
            this BrainScope<BrainContext, TResult> scope,
            IWorldSnapshot snapshot,
            long? knowledgeVersion = null)
        {
            if (scope == null)
                throw new ArgumentNullException(nameof(scope));

            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));

            string snapshotId = snapshot.Id;
            if (string.IsNullOrWhiteSpace(snapshotId))
                throw new ArgumentException(
                    "A snapshot ID is required.", nameof(snapshot));

            var selectorContext = new BrainContext(snapshot, snapshotId);
            var brainContext = new BrainContext(snapshot, snapshotId);

            return scope.RunStep(selectorContext, brainContext, knowledgeVersion);
        }
    }
}