# BrainFramework

BrainFramework điều phối một bước ra quyết định trong Unity. Project đưa dữ liệu vào một `BrainScope`, scope chọn một brain và trả về `BrainReport`. Brain có thể là một hàm luật, hàm điều khiển hiện có hoặc lời gọi mô hình. Project dùng kết quả để cập nhật gameplay hoặc vật lý.

## Tích hợp trong 15–30 phút

Mốc thời gian dưới đây dành cho một scene chạy thử và một điểm ra quyết định đã có sẵn trong project đích.

| Thời gian | Việc cần làm | Kết quả |
| --- | --- | --- |
| 0–5 phút | Chép thư mục `BrainFramework` vào `Assets/Scripts/` của project đích, giữ các tệp `.meta` đi kèm. | Unity biên dịch được `using BrainFrameWork;`. |
| 5–15 phút | Tạo `BrainQuickStart.cs`, gắn vào một GameObject trống và bấm **Play**. | Console hiện hai kết quả `move` và `stop`. |
| 15–30 phút | Chọn một điểm ra quyết định. Đăng ký hàm hiện có trong `Awake`, `Start` hoặc hàm khởi tạo của agent. Gọi `Step` tại nơi project đã thu thập đủ dữ liệu và dùng kết quả ở đoạn xử lý tiếp theo. | Một quyết định thực tế đi qua framework và có `BrainReport` để kiểm tra. |

Thư mục chứa mã C# dùng `UnityEngine` và các API chuẩn của .NET. Có thể chạy ví dụ bằng Unity 6, cùng dòng Editor với project nguồn (phiên bản `6000.6.3f1`). Ví dụ dùng dữ liệu giả lập nên chỉ cần một GameObject trống. Nếu project dùng `.asmdef` cho gameplay, đặt mã framework trong một assembly mà gameplay tham chiếu được. Namespace phân biệt chữ hoa chữ thường và được khai báo là `BrainFrameWork`.

### Code chạy thử độc lập

Tạo `BrainQuickStart.cs` trong project đích và dán toàn bộ đoạn sau.

```csharp
using BrainFrameWork;
using UnityEngine;

public sealed class BrainQuickStart : MonoBehaviour
{
    private BrainScope<float, float> scope;

    private void Awake()
    {
        var runtime = new BrainRuntime();
        scope = runtime.CreateScope<float, float>("movement");
        scope.RegisterBrain("move", gap => 3f);
        scope.RegisterBrain("stop", gap => 0f);
        scope.RegisterSelector((gap, ids) => gap < 2f ? "stop" : "move");
    }

    private void Start()
    {
        Decide(5f);
        Decide(1f);
    }

    private void Decide(float gap)
    {
        var report = scope.Step(gap);
        if (report.HasResult)
        {
            Debug.Log($"[BrainQuickStart] #{report.StepNumber} {report.BrainId} => {report.Result}");
        }
    }
}
```

Lọc Console theo `BrainQuickStart` để thấy `#1 move => 3` và `#2 stop => 0`. Khi đưa vào gameplay, thay `gap` bằng dữ liệu agent đọc tại thời điểm ra quyết định, và thay các hàm trả số mẫu bằng policy của project. Với scope có một brain, có thể bỏ `RegisterSelector`.

## Ví dụ tích hợp vào Traffic Jam Simulation

`VehicleAgent` và `AIFVehicleAgent` hiện tự gọi các hàm ra quyết định. Các đoạn dưới đây là code mẫu để tích hợp thủ công. Luồng ít thay đổi nhất là `TrafficLaneManager.FixedUpdate` gọi `VehicleAgent.StepSimulation`, nơi agent cập nhật thông tin xe trước rồi chọn giữa IDM và `TrafficInferenceEngine.PredictAcceleration`.

**1. Thêm namespace ở đầu `VehicleAgent.cs`.**

```csharp
using BrainFrameWork;
```

**2. Đặt field và hàm sau bên trong lớp `VehicleAgent`. Gọi `ConfigureAccelerationBrain();` ở cuối `Awake()` hiện có.** Mỗi xe có scope riêng. Delegate đọc `_inferenceEngine` khi step chạy, sau khi `TrafficLaneManager` đã cấp engine qua `Initialize`.

```csharp
private BrainScope<(float Speed, float Gap, float RelativeSpeed), float> accelerationScope;

private void ConfigureAccelerationBrain()
{
    const string idm = "idm";
    const string sentis = "sentis";

    var runtime = new BrainRuntime();
    accelerationScope = runtime.CreateScope<(float Speed, float Gap, float RelativeSpeed), float>(
        "vehicle-acceleration");

    accelerationScope.RegisterBrain(idm, _ => CalculateIDMAcceleration());
    accelerationScope.RegisterBrain(sentis, input =>
        _inferenceEngine.PredictAcceleration(input.Speed, input.Gap, input.RelativeSpeed));

    accelerationScope.RegisterSelector((input, ids) =>
        controlMode == ControlMode.SentisInference &&
        _inferenceEngine != null && _inferenceEngine.IsModelReady
            ? sentis
            : idm);
}
```

**3. Thay đoạn khởi tạo `acceleration` và khối `if/else` chọn IDM hoặc Sentis trong `StepSimulation`.** Đặt code ngay sau `UpdateLeaderPerception(...)`, trước đoạn điều chỉnh gia tốc theo `hurryFactor`. Phần còn lại của hàm dùng tiếp biến `acceleration` để cập nhật vận tốc, đèn phanh và vị trí.

```csharp
var report = accelerationScope.Step((currentSpeed, distanceToLeader, relativeVelocity));
float acceleration = report.HasResult ? report.Result : CalculateIDMAcceleration();
```

Kiểm tra `report.BrainId` bằng breakpoint hoặc log tại một tick. Chế độ `IntelligentDriverModel` cho `idm`. Chế độ `SentisInference` cho `sentis` khi model đã sẵn sàng, và cho `idm` khi thiếu engine hoặc model chưa sẵn sàng.

### Scene dùng `AIFVehicleAgent`

Thêm `using BrainFrameWork;` ở đầu `AIFVehicleAgent.cs`. Đặt field và hàm sau trong lớp, rồi gọi `ConfigurePolicyBrain();` ở cuối `Start()` hiện có. `PredictAIPolicy` vẫn dùng fallback sẵn có khi worker chưa được tạo.

```csharp
private BrainScope<
    (float Speed, float Gap, float RelativeSpeed, float TargetSpeed, float RoadOffset,
     float LeftDistance, float RightDistance, bool LeaderBraking, bool PedestrianAhead),
    (DrivingMode mode, float accel, float steer)> policyScope;

private void ConfigurePolicyBrain()
{
    policyScope = new BrainScope<
        (float Speed, float Gap, float RelativeSpeed, float TargetSpeed, float RoadOffset,
         float LeftDistance, float RightDistance, bool LeaderBraking, bool PedestrianAhead),
        (DrivingMode mode, float accel, float steer)>("aif-vehicle-policy");

    policyScope.RegisterBrain("traffic-policy", input => PredictAIPolicy(
        input.Speed, input.Gap, input.RelativeSpeed, input.TargetSpeed, input.RoadOffset,
        input.LeftDistance, input.RightDistance, input.LeaderBraking, input.PedestrianAhead));
}
```

Trong `FixedUpdate`, sau khi tính `effectiveGap` và `relSpeed`, thay lời gọi `PredictAIPolicy(...)` đang gán ba biến đầu ra bằng đoạn sau. Scope có đúng một brain và tự chọn brain đó mỗi tick. `currentDrivingMode` và các kiểm tra `EmergencyShield`, `SafeYielding` tiếp tục dùng kết quả ở phần code bên dưới.

```csharp
var report = policyScope.Step((
    currentSpeed, effectiveGap, relSpeed, effectiveTargetSpeed, normalizedRoadOffset,
    distToCarLeft, distToCarRight, isFrontCarBraking, hasPedestrianObstacle));
var (aiSelectedMode, predictedAccel, predictedSteer) = report.Result;
```

## Tra cứu API

Trong các chữ ký dưới đây, `TObs` là `TObservation`, còn `TResult` là kiểu giá trị do brain trả về. Các liên kết dẫn tới file khai báo trong thư mục framework.

| Kiểu | API công khai | Hành vi |
| --- | --- | --- |
| [BrainRuntime](BrainRuntime.cs) | `new BrainRuntime()`, `CreateScope<TObs, TResult>(string scopeId)`, `GetScope<TObs, TResult>(string scopeId)` | Tạo và lấy scope theo ID trong cùng runtime. ID phải có nội dung và duy nhất trong runtime. `GetScope` cần đúng hai kiểu đã khai báo khi tạo. |
| [BrainScope](BrainScope.cs) | `new BrainScope<TObs, TResult>(string id)`, `Id` | Có thể tạo scope trực tiếp hoặc quản lý theo ID qua runtime. |
| [BrainScope](BrainScope.cs) | `RegisterBrain(string brainId, Func<TObs, TResult> evaluate)` | Đăng ký hàm xử lý theo ID duy nhất trong scope. |
| [BrainScope](BrainScope.cs) | `RegisterSelector(Func<TObs, IReadOnlyList<string>, string> select)` | Đặt hoặc thay hàm chọn brain. Hàm nhận observation và danh sách ID theo thứ tự đăng ký. |
| [BrainScope](BrainScope.cs) | `Step(TObs observation, long? knowledgeVersion = null)`, `RunStep(TObs selectorObservation, TObs brainObservation, long? knowledgeVersion)` | `Step` dùng chung observation. `RunStep` nhận hai giá trị cùng kiểu `TObs`. Cả hai chạy đồng bộ và trả `BrainReport<TResult>`. |
| [Brain](Brain.cs) | `new Brain<TObs, TResult>(string id, Func<TObs, TResult> evaluate)`, `Id`, `Evaluate(TObs observation)` | Bọc và gọi trực tiếp hàm xử lý. Khi dùng scope, `RegisterBrain` tạo đối tượng này. |
| [BrainReport](BrainReport.cs) | `ScopeId`, `StepNumber`, `BrainId`, `HasResult`, `Result`, `SnapshotId`, `KnowledgeVersion`, `SelectorReads`, `BrainReads` | `StepNumber` bắt đầu từ 1 trong mỗi scope. Hai danh sách ghi lại ID các query đọc thành công theo thứ tự, gồm cả lượt đọc lặp. Observation thông thường cho `SnapshotId = null` và danh sách đọc rỗng. |
| [BrainReport](BrainReport.cs) | `new BrainReport<TResult>(string scopeId, long stepNumber, string brainId, bool hasResult, TResult result, string snapshotId, long? knowledgeVersion, IReadOnlyList<string> selectorReads, IReadOnlyList<string> brainReads)` | Scope tạo report trong luồng thông thường. Nếu tự tạo để cung cấp dữ liệu khác, truyền hai danh sách đọc hợp lệ, có thể dùng `Array.Empty<string>()`. |
| [BrainSnapshotExtensions](BrainScope.cs) | `StepSnapshot<TResult>(this BrainScope<BrainContext, TResult> scope, IWorldSnapshot snapshot, long? knowledgeVersion = null)` | Tạo hai `BrainContext` từ cùng snapshot để theo dõi lần đọc của selector và brain riêng biệt. Snapshot cần ID có nội dung. |
| [IWorldSnapshot và WorldQuery](IWorldSnapshot.cs) | `IWorldSnapshot.Id`, `IWorldSnapshot.Read<T>(WorldQuery<T> query)`, `new WorldQuery<T>(string id)`, `WorldQuery<T>.Id` | Project triển khai snapshot và quy định query nào đọc được kiểu dữ liệu nào. Query ID phải có nội dung. |
| [BrainContext](BrainContext.cs) | `SnapshotId`, `Read<T>(WorldQuery<T> query)`, `CopyReads()`, `Close()` | Đọc qua snapshot, lấy bản sao danh sách query đã đọc hoặc đóng context. Sau `Close()`, `Read` báo lỗi. `StepSnapshot` tạo context và scope đóng từng context sau khi dùng. |
| [KnowledgeSnapshot](KnowledgeStore.cs) | `new KnowledgeSnapshot<T>(T value, string version)`, `Value`, `Version` | Gói dữ liệu với chuỗi nhận diện phiên bản. |
| [KnowledgeStore](KnowledgeStore.cs) | `new KnowledgeStore<T>(T initialValue, long initialVersion = 0)`, `Current`, `Replace(T value)` | Giữ phiên bản hiện tại trong bộ nhớ. `Replace` tăng revision và trả snapshot mới với chuỗi `memory:<revision>`. |
| [FileKnowledgeSource](FileKnowledgeSource.cs) | `new FileKnowledgeSource<T>(string path, Func<ReadOnlyMemory<byte>, T> parse)`, `Read()` | Mỗi `Read()` đọc tệp và tính `sha256:<hash>`. Nội dung trùng phiên bản đang giữ sẽ dùng lại snapshot đã parse. |

### Hành vi cần biết khi ghép vào gameplay

- Scope có một brain sẽ tự chọn brain đó nếu chưa đăng ký selector. Scope rỗng hoặc scope có nhiều brain mà thiếu selector sẽ ném `InvalidOperationException`.
- Selector trả `null` để bỏ qua tick. Report có `HasResult = false`, `BrainId = null`, `Result = default(TResult)` và `KnowledgeVersion = null`. Kiểm tra `HasResult` trước khi áp dụng kết quả. ID chưa đăng ký gây `InvalidOperationException`.
- ID của runtime và brain phân biệt chữ hoa chữ thường. Chạy các step tuần tự. Scope chặn gọi step lồng nhau và chặn đăng ký trong lúc đang chạy. Ngoại lệ từ selector hoặc brain được truyền về nơi gọi.
- Framework ghi `Debug.Log` khi chạy step và đọc context. Với nhiều agent chạy trong `FixedUpdate`, đo chi phí trong Unity Profiler và chọn nhịp ra quyết định phù hợp với gameplay.

## Tùy chọn sau khi chạy được quyết định đầu tiên

### Theo dõi dữ liệu đã đọc bằng snapshot

Dùng `StepSnapshot` khi cần xem selector và brain đã đọc dữ liệu nào. Chép component dưới đây thành `BrainSnapshotExample.cs` và gắn lên một GameObject để thử. `GapSnapshot` chụp giá trị khoảng cách khi được tạo. Đọc dữ liệu trong callback và lưu giá trị cần dùng sau callback, vì `BrainContext` có vòng đời gắn với bước xử lý.

```csharp
using System;
using BrainFrameWork;
using UnityEngine;

public sealed class BrainSnapshotExample : MonoBehaviour
{
    private static readonly WorldQuery<float> Gap = new WorldQuery<float>("gap");

    private void Start()
    {
        var scope = new BrainRuntime().CreateScope<BrainContext, float>("snapshot-movement");
        scope.RegisterSelector((context, ids) => context.Read(Gap) > 0f ? "move" : null);
        scope.RegisterBrain("move", context => Mathf.Clamp(context.Read(Gap), 0f, 3f));

        var report = scope.StepSnapshot(new GapSnapshot("tick-1", 5f));
        Debug.Log($"[{report.SnapshotId}] {report.BrainId} => {report.Result}; " +
                  $"selector={string.Join(",", report.SelectorReads)}, " +
                  $"brain={string.Join(",", report.BrainReads)}");
    }

    private sealed class GapSnapshot : IWorldSnapshot
    {
        private readonly float gap;

        public string Id { get; }

        public GapSnapshot(string id, float gap)
        {
            Id = id;
            this.gap = gap;
        }

        public T Read<T>(WorldQuery<T> query)
        {
            if (query is WorldQuery<float> && query.Id == Gap.Id)
            {
                return (T)(object)gap;
            }

            throw new ArgumentException($"Unsupported query: {query.Id}", nameof(query));
        }
    }
}
```

Console sẽ cho `[tick-1] move => 3; selector=gap, brain=gap`. Khi áp dụng vào project, chụp dữ liệu từ scene vào snapshot một lần cho mỗi tick. Hai context đọc cùng snapshot, nên dữ liệu snapshot cần ổn định trong suốt tick.

### Lưu phiên bản cấu hình

`KnowledgeStore<T>` phù hợp với cấu hình thay trong bộ nhớ. `FileKnowledgeSource<T>` phù hợp khi có một tệp cục bộ và hàm parse do project cung cấp. Gọi `Read()` ở lúc nạp hoặc reload cấu hình vì phương thức thực hiện I/O đồng bộ. Dùng dữ liệu bất biến hoặc tạo bản sao trước khi lưu nếu cần giữ nguyên giá trị của các snapshot cũ.

```csharp
var settings = new KnowledgeStore<float>(initialValue: 2f);
var updated = settings.Replace(2.5f); // updated.Version == "memory:1"
```

`KnowledgeSnapshot<T>.Version` là `string`, còn `BrainReport.KnowledgeVersion` là `long?` do nơi gọi truyền vào `Step`, `RunStep` hoặc `StepSnapshot`. Nếu project có revision dạng số, truyền revision tương ứng với cấu hình mà brain thực sự đã dùng. Với mã băm từ file, ghi `snapshot.Version` cùng report trong log hoặc telemetry của project và có thể để `KnowledgeVersion` mặc định là `null`.

## Kiểm tra khi tích hợp

| Triệu chứng | Điểm cần kiểm tra |
| --- | --- |
| Unity báo không tìm thấy namespace hoặc kiểu | Kiểm tra chính tả `BrainFrameWork`, các tệp `.cs` đã được import và tham chiếu assembly nếu dùng `.asmdef`. |
| Scope báo thiếu selector | Đăng ký `RegisterSelector` trước step đầu tiên nếu có từ hai brain trở lên. |
| Selector trả ID lạ | So sánh ID trả về với chuỗi đã truyền vào `RegisterBrain`, kể cả chữ hoa chữ thường. |
| `HasResult` là `false` | Kiểm tra điều kiện trả `null` trong selector và hành vi project áp dụng khi bỏ bước. |
| Thiếu `SnapshotId` hoặc danh sách query rỗng | Dùng `StepSnapshot` với `BrainContext` và đọc dữ liệu bằng `context.Read(query)` trong callback tương ứng. |
