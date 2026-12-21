# Hijack Highway | 36 câu phỏng vấn Unity có đáp án

**Cách ôn.** Đọc câu hỏi, che đáp án, tự nói trong 45–60 giây. Mở code để chỉ ra một quyết định và một giới hạn. Các câu trả lời mẫu dùng ngôi “em”. Chỉ nhận phần mình thực sự làm và có thể giải thích. Phần “sẽ kiểm tra” là đề xuất, chưa phải kết quả chạy.

**Nếu còn 20 phút** hãy ôn câu 1, 3, 6, 9, 11, 15, 21, 25, 28, 33 và 36. Nếu có laptop, mở [sơ đồ](ARCHITECTURE.md) và ba file [Jump](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/SlowMoJumpingState.cs), [Score](Assets/_Project/Scripts/Gameplay/Managers/ScoreManager.cs), [Pool](Assets/_Project/Scripts/Systems/Pool/ObjectPooler.cs). Đường dẫn rút gọn trong bài tính từ Assets/_Project/Scripts.

## A. Giới thiệu và kiến trúc

### 01. Em giới thiệu project trong 45 giây được không?

“Hijack Highway là endless runner 3D màn hình dọc. Người chơi vừa lái vừa tìm xe tiếp theo trước khi hết xăng. Em tập trung vào trải nghiệm điều khiển một ngón và việc xử lý mục tiêu đang chuyển động. Ví dụ, một cú chạm ngay trước khi combo hết hạn vẫn phải có giá trị dù nhân vật cần thêm thời gian để đáp. Em tách thời điểm khóa mục tiêu khỏi thời điểm cộng thưởng, rồi kiểm tra xe có còn là lần spawn ban đầu hay không. Em cũng có benchmark riêng cho traffic và có thể mở source để giải thích các giới hạn của phép đo.”

**Nếu được chọn một đoạn demo**, mở pha bắt xe sát hạn. Nói rõ người chơi thấy gì, sau đó mới mở LockCatch và LandCatch.

### 02. Từ khi mở SampleScene đến khi nhân vật chạy có những lớp nào?

Bootstrapper thiết lập môi trường và theo dõi sceneLoaded. Nếu scene thiếu GameSessionManager thì tạo nó. Manager lo trạng thái phiên và bảo đảm các dịch vụ cần thiết tồn tại. PlayerController quản lý state nhân vật. HUD và các hệ thống phản hồi nghe sự kiện liên quan. Vậy Pause là chuyện của phiên, còn nhảy là chuyện của nhân vật.

**Hỏi sâu — Vì sao vừa Awake vừa Start đọc save?** Thứ tự Awake giữa các object có thể khiến service chưa đăng ký. ScoreManager thử lấy sớm để có baseline rồi đọc lại ở Start trước khi dựng nhiệm vụ. Phương án rõ hơn khi mở rộng là có một bước khởi tạo với tín hiệu sẵn sàng cụ thể.

### 03. FSM của em thực sự chạy thế nào?

PlayerController giữ các instance state và chuyển tiếp Update, FixedUpdate tới CurrentState. TransitionToState bỏ qua null hoặc chính state hiện tại, lấy dữ liệu nguyên nhân thất bại nếu cần, gọi Exit của state cũ, gán state mới rồi gọi Enter. Những thao tác như đăng ký input và đọc xăng của xe cũ nằm ở biên chuyển state.

**Bẫy.** Nếu lấy LastMissedVehicle sau Exit, tham chiếu mục tiêu có thể đã bị xóa. Phải chụp thông tin trước khi dọn trạng thái. Tái sử dụng state giảm tạo object nhưng buộc reset cờ, bộ đệm và tham chiếu mỗi lượt.

### 04. Tại sao Green Hook dùng partial mà không có state riêng?

Green Hook có logic neo, thả, đu và chọn điểm đáp riêng nhưng dùng lại bước lao xuống, khóa xe và bàn giao cho Riding. partial cho phép tách file mà vẫn giữ một object và cùng vòng đời. Chi phí là các phần có thể đọc bất cứ private field nào của nhau. Nếu luật đu tiếp tục phát triển, em sẽ tách phép tính quỹ đạo thành một bộ tính nhận vị trí, vận tốc, neo và dt, trả trạng thái mới. FSM vẫn quyết định chuyển pha.

**Phân biệt.** CatchPayout là kiểu độc lập có thể gọi trực tiếp. SlowMoJumpingState.Grapple.cs chỉ là cách tổ chức cùng một lớp.

### 05. Service Locator khác Dependency Injection ở đâu?

ServiceLocator.TryGet cho phép caller tự tìm dịch vụ. Ở constructor injection, bên tạo object đưa dependency vào và có thể xem yêu cầu ngay từ chữ ký. Locator gọn khi nối các MonoBehaviour hiện có nhưng dễ giấu phụ thuộc và gây lỗi thứ tự khởi tạo.

**Ví dụ thực tế.** ScoreManager.TryGetProfile hỏi ISaveService rồi vẫn cần JsonSaveService để dùng Data và nghiệp vụ hồ sơ. Em chưa tách hoàn toàn khỏi JSON. Nếu muốn đổi backend, em sẽ thêm interface hồ sơ có các thao tác đọc baseline và ghi checkpoint, thay vì để caller sửa cả Data.

### 06. Sự kiện nào chạy khi bắt xe? Làm sao tránh cộng thưởng hai lần?

PlayerController.LandCatch nhận xe và CatchLock. Sau khi chuyển sang Riding, nó gọi ScoreManager.RecordCatch. Điểm, Fever và mission do manager cập nhật. Sau đó CatchFeedback được phát qua OnCatchLanded để HUD, âm thanh, VFX và hệ thống xe hiếm phản hồi. Em không để mỗi listener tự tính lại phần thưởng bắt xe. Rush có đường xử lý tự động riêng.

**Nếu một subscriber ném exception?** Multicast delegate thông thường gọi đồng bộ theo danh sách. Exception không xử lý có thể chặn callback kế tiếp. Em sẽ giữ thay đổi trạng thái bắt buộc ở luồng chính, theo dõi lỗi từng hệ thống phụ và không dựa vào thứ tự giữa hai listener để quyết định điểm.

### 07. Khi nào đăng ký sự kiện trong OnEnable hay Start?

Nếu chỉ nên nhận khi component đang bật, em ghép OnEnable với OnDisable như HUDView. Nếu cần nghe suốt vòng đời object, có thể ghép Start với OnDestroy như ScoreManager. Nếu object được pool, disable không đồng nghĩa bị destroy. Static event có thể tiếp tục giữ delegate tới object cũ.

**Cách tìm lỗi.** Chạy lại scene nhiều lần, ghi số lần một lần đáp kích hoạt callback và instance ID. Nếu tăng dần, kiểm tra các cặp += và -=, nhất là lambda tạo mới khi unsubscribe.

## B. Điều khiển và toán gameplay

### 08. Điều khiển một ngón có gì khó hơn việc đọc TouchPhase?

Cần biết thao tác bắt đầu trong trạng thái nào. Một cú nhấn trên không có thể bắt được xe trước khi người chơi nhấc tay. Nếu release luôn có nghĩa là nhảy, nhân vật sẽ vừa đáp lại tự bật đi. MobileInputService ghi beganRiding, pressedRide và rideVersion để kiểm tra ngữ cảnh lúc thả. Còn khi rẽ, thao tác thuộc về giao lộ.

**Mở code.** Core/Input/MobileInputService.cs, tìm StillRiding và beganRiding. Demo chạm trên không, giữ qua lúc đáp rồi nhả.

### 09. Làm sao chọn đúng xe khi hai xe cùng chạm vòng?

LandingTargetSelector.Find dùng OverlapSphereNonAlloc để lấy ứng viên. Với mỗi collider hợp lệ, clamp tọa độ X và Z của tâm vòng vào bounds để lấy điểm gần nhất. So bình phương khoảng cách tới điểm đó với bình phương bán kính. Cách này cho phép xe dài chạm mép dù tâm xe còn xa.

Sau đó xếp hạng theo 1,4 × độ lệch ngang² + độ lệch dọc² + 0,35 × khoảng cách mép². Xe ở phía sau chịu thêm điểm phạt, xe vừa được nhắm hợp lệ được trừ 2,5. Điểm thấp nhất thắng. Nếu hai điểm bằng nhau, quy tắc hiện tại giữ ứng viên đã gặp trước.

**Giới hạn.** Bounds là hộp song song trục thế giới. Xe xoay chéo có thể tạo vùng trống ở góc hộp. Nếu thấy sai nhiều, đo lại rồi cân nhắc chuyển điểm về local space của BoxCollider.

### 10. Tại sao dùng NonAlloc? Có chắc không mất mục tiêu?

Buffer 24 phần tử được dùng lại, tránh trả về một mảng collider mới ở mỗi truy vấn. Chi phí broad phase, đọc bounds và GetComponentInParent vẫn còn. Một xe có thể chiếm nhiều phần tử. Khi count bằng độ dài mảng thì có nguy cơ bị cắt, chưa đủ chứng minh chắc chắn đã tràn.

Em sẽ đếm số khung chạm trần trong development build, kiểm tra layer và trigger, rồi mới đổi kích thước hoặc lọc thêm. Không giả định thứ tự Unity trả về là gần nhất.

### 11. Em tính quỹ đạo nhảy sang một xe đang chạy bằng cách nào?

Trong UpdateFloatingGlidePhase, tiến độ t được chuẩn hóa theo thời lượng lượn. Thành phần 4t(1−t) bằng 0 ở hai đầu và bằng 1 tại giữa. Code còn điều chỉnh dáng cung và nội suy độ cao nền. Khi khóa xe, UpdateDivePhase lấy lại RoofPivot của xe đang di chuyển mỗi frame, nội suy từ điểm bắt đầu lao và thêm một cung thấp.

**Bẫy tài liệu cũ.** ParabolicJumpPredictor có file riêng nhưng luồng này tính trực tiếp trong SlowMoJumpingState. Không nên nói game đang giải bài toán đạn đạo dự đoán vận tốc đích. Đây là quỹ đạo arcade bám điểm đích cập nhật.

### 12. Vì sao không dùng AddForce cho cả cú nhảy?

Game cần quỹ đạo dễ đọc, thời gian điều khiển nhất quán và cuối cú nhảy khớp với nóc xe. Điều khiển vị trí theo tiến độ cho phép kiểm soát các yêu cầu này. Đổi lại phải tự xác minh mục tiêu và xử lý tình huống vượt vật cản giữa hai frame. Nếu va chạm vật lý xuyên đường đi là yêu cầu bắt buộc, em sẽ cân nhắc sweep giữa vị trí trước và sau rồi đo chi phí.

**Câu phụ.** FixedUpdate phù hợp với bước mô phỏng vật lý. Không phải mọi chuyển động đều phải đặt trong FixedUpdate. Luồng nhảy này dùng Update và đồng hồ điều khiển riêng.

### 13. Green Hook giữ cảm giác đu thay vì kéo thẳng về neo bằng cách nào?

Trong StepSwing, khi dây căng, lực kéo hướng về neo phụ thuộc độ giãn và vận tốc theo hướng dây. Có thể đọc gần đúng là 115 × độ giãn − 15 × dot(vận tốc, hướng vào neo), rồi clamp lực trong khoảng 0–155. Khi đang lao nhanh vào neo, thành phần giảm chấn giảm lực kéo. Khi đang văng ra xa, lực kéo tăng. Thành phần chuyển động tiếp tuyến vẫn tạo vòng cung.

**Hỏi sâu — Nếu FPS thấp?** Bước tích phân dài có thể làm lực thay đổi đột ngột. Em sẽ so cùng input ở 30 và 60 FPS, ghi độ căng, vận tốc cực đại và chiều cao thấp nhất trước khi thay đổi bước mô phỏng. Đây là hệ đu có hỗ trợ arcade, không cam kết bảo toàn cơ năng.

### 14. Buffer và grace period khác nhau chỗ nào?

Buffer nhớ thao tác đến hơi sớm để dùng khi có điều kiện. Grace nhớ điều kiện vừa biến mất để chấp nhận thao tác đến hơi muộn. Với vòng đáp thường, EarlyCatch là 0,12 giây, LateCatch là 0,10 giây và có hỗ trợ cho lượt đầu. Chạm trong 0,08 giây khóa đầu vẫn phải đợi CatchArmed. Thời gian lượn và thời gian thực có thể khác khi tutorial làm chậm.

**Phản biện.** Nới cửa sổ quá nhiều làm người chơi có cảm giác game tự chọn xe. Em giữ điều kiện xe hợp lệ và kiểm tra phiên bản spawn thay vì tăng vô hạn bán kính.

### 15. Tại sao chốt Perfect khi khóa xe nhưng chờ đáp mới tính điểm?

Ví dụ xe được khóa ở 4,45 giây, còn hạn combo là 4,5 giây. Nếu lao xuống mất 0,22 giây thì khi đáp đã là 4,67 giây. Tính tại lúc đáp sẽ mất combo vì animation. Trả điểm ngay lúc nhấn lại cho phép nhận thưởng dù xe đã biến mất. CatchLock lưu thời điểm và chuỗi dự kiến. Game chỉ ghi nhận sau khi đáp đúng xe, rồi bắt đầu cửa sổ mới.

**Câu gài.** Điều kiện là now nhỏ hơn chainDeadline. Tại đúng 4,5 giây, chuỗi mới bắt đầu. Đây là thời gian game, không nhất thiết bằng thời gian đồng hồ ngoài đời.

### 16. Update, FixedUpdate, LateUpdate và unscaledDeltaTime được dùng ra sao?

PlayerController chuyển Update và FixedUpdate tới state hiện tại. Jump dùng unscaledDeltaTime cho pha lao và bù tốc độ khi hướng dẫn. PlayerVisualAnimator chỉnh tư thế sau khi animation cập nhật trong LateUpdate. Pause đặt timeScale về 0 nhưng unscaledDeltaTime vẫn chạy, nên Jump.Update kiểm tra pause trước khi cộng thời gian.

**Nếu pause lúc giữ dây?** Khi input bị tắt, trạng thái giữ có thể về false. CancelBufferedInput xóa cạnh giữ cũ và lệnh chờ. Nếu không, resume dễ bị hiểu là một lần release hoặc Perfect. Khóa đã xác nhận vẫn phải tiếp tục.

### 17. Em kể một lỗi gameplay có nguyên nhân khó nhận ra.

“Trước đây khi kết thúc Green Hook, code dùng thời gian giả lập ở giữa cú lượn để đánh dấu Perfect. ScoreManager lại lấy cùng giá trị cộng vào AIR, nên hai lượt bay bằng nhau có thể được ghi khác nhau. Em tách thời gian trên không khỏi cờ earnedPerfect và truyền kết quả trước Exit.”

**Cách chứng minh.** So hai lượt gần bằng thời lượng, chỉ khác release Perfect. AIR phải gần nhau, điểm Perfect được phép khác. Thử pause thêm năm giây và kiểm tra AIR không tăng thêm năm. Đây là test đề xuất, không tuyên bố đã pass.

### 18. Hãy tính tay một lần nhận thưởng.

Giả sử combo 3, Perfect liên tiếp lần ba, stunt 3, còn 15% xăng, AIR 1,2 giây, chưa áp dụng hệ số. Redline được 11. AIR là floor(1,2 × 5) = 6. Hai link được 4. Perfect thêm 8, mốc combo 3 thêm 3, Backflip thêm 4. Tổng **36 coin** trước hệ số. Fever đầu vào là 0,48 + 2 × 0,015 + 0,15 = **0,66**. AddFeverCharge còn xét trạng thái hiện tại.

**Câu phụ.** AIR cho điểm tối đa 16 dù số giây thống kê có thể cao hơn. Grade dùng xăng xe cũ, không dùng bình xăng đầy vừa nhận.

## C. C#, bộ nhớ và hiệu năng

### 19. Vì sao CatchLock, CatchFeedback và CatchPayout là readonly struct?

Chúng mô tả dữ liệu tại một thời điểm và có thể truyền theo giá trị. readonly giúp tránh sửa trường sau khi khởi tạo. CatchFeedback vẫn giữ tham chiếu tới BaseVehicle. Xe đó vẫn có thể bị thay đổi hoặc tái sử dụng. Nếu lưu qua nhiều frame, em sẽ lưu thêm dữ liệu bất biến cần thiết hoặc phiên bản spawn.

**Câu gài.** Struct không đồng nghĩa luôn nằm trên stack hay toàn hệ thống zero GC. Boxing sang object, capture trong closure và nội suy chuỗi đều có thể phát sinh cấp phát. Struct lớn còn tốn chi phí sao chép.

### 20. Object pool hoạt động thế nào, có còn Instantiate không?

ObjectPooler dùng Dictionary với khóa theo prefab và Queue<GameObject> cho các instance chờ. Khi spawn, lấy object còn hợp lệ hoặc tạo thêm nếu cạn. Khi trả, gọi OnDespawn, tắt object, đặt lại parent và enqueue nếu nhận diện được prefab. Tập returned giúp chặn trả trùng.

**Điểm dễ sai.** SetActive(true) được gọi trước callback OnSpawn trong pool này. OnEnable có thể quan sát trạng thái cũ nếu dựa vào dữ liệu chỉ mới reset ở OnSpawn. Em sẽ kiểm tra timer, xăng, shield, vận tốc, vật liệu và subscription khi thêm xe mới. Không nên prewarm quá lớn vì bộ nhớ vẫn bị giữ.

### 21. Tại sao kiểm tra null và activeSelf vẫn chưa đủ?

Giả sử người chơi nhắm xe A ở lần spawn 17. Pool thu hồi xe rồi dùng đúng instance đó cho xe mới ở lần 18. Reference vẫn bằng nhau và object đã active. BaseVehicle tăng SpawnVersion lúc OnSpawn. Dive so bản lưu với bản hiện tại, đồng thời xét isActiveAndEnabled và CanBeHijacked.

**Hỏi sâu.** Đây là lỗi định danh theo vòng đời. Unity fake-null lại là trường hợp wrapper C# còn tồn tại nhưng object native đã bị hủy. Với UnityEngine.Object, toán tử == có ngữ nghĩa riêng, còn ?. và ?? kiểm tra null theo CLR nên không thay thế được kiểm tra Unity ở mọi vị trí.

### 22. Vì sao không cho mọi xe so với nhau?

Với n xe, xét mọi cặp không thứ tự cần n(n−1)/2 phép so. 100 xe tương đương 4.950 cặp. TrafficAvoidance.IndexTraffic gom mẫu theo ô dọc đường. Phần né phía trước duyệt ô hiện tại và ô tiếp theo để giảm ứng viên.

**Giới hạn.** Không nên tuyên bố toàn bộ traffic là O(n). Nếu xe dồn vào cùng ô thì so sánh trong ô vẫn có thể gần O(n²). Cần kiểm tra chiều dài ô tương ứng tầm nhìn và tình huống nằm ở hai phía biên ô. Các nhánh như xử lý xe ngược chiều có vòng quét riêng.

### 23. Có gì khác nhau giữa draw call, batch và SetPass?

Draw call là yêu cầu vẽ hình học. Batch là nhóm công việc render Unity thống kê sau các bước gom hoặc chuẩn bị. SetPass phản ánh việc thiết lập shader pass. Ba số này liên quan nhưng không thể thay thế nhau. Nhiều draw có thể dùng cùng pass. SRP Batcher có thể giảm chi phí CPU thiết lập trạng thái ngay cả khi số draw không đổi tương ứng.

**Trên project.** Mở Frame Debugger, chọn một xe gần và một xe xa, xem submesh, material và pass. Chỉ ra cụ thể phần nào được gộp. Không đoán số draw từ số GameObject.

### 24. Em giảm chi phí render xe ở xa ra sao?

TrafficFarBaker gộp thân và bánh xe dân sự thành mesh xa với một submesh, dùng bảng màu và dữ liệu specular để giữ đặc tính vật liệu. BaseVehicle chuyển sang bản xa khi vượt 25 đơn vị và quay về bản gần khi về khoảng 20. Hai ngưỡng tạo hysteresis, tránh đổi liên tục quanh một khoảng cách.

**Đánh đổi.** Mesh đã gộp không thể hiện chuyển động bánh độc lập như xe gần. Xe người chơi và xe có thay đổi vật liệu cần đi theo nhánh phù hợp. Khi sửa model gốc phải bake lại. Cần so góc camera, màu và bóng ở cả hai ngưỡng.

### 25. Draw calls giảm 149 xuống 97 nghĩa là game nhanh hơn 35%?

Không. Mức giảm là 52/149 ≈ **34,9% số draw calls** trong hai mẫu lịch sử. Hai mẫu cùng Windows Unity Editor, Mobile tier, 1076×605, 30 giây. SetPass 40 → 39. P95 khung hình 17,81 → 18,06 ms. Quãng đường cũng khác, 819 và 740 m. Dữ liệu này hỗ trợ kết luận giảm số lệnh vẽ trong mẫu, chưa chứng minh FPS tăng hay hiệu năng Android.

**Nếu gặp câu hỏi khó**, mở [samples42.txt](Tests/Performance/samples42.txt), tìm s_base_ed_mobile và s_after_ed_mobile. Nói rõ đây là dữ liệu có trước đợt refactor CV05.

### 26. 60 FPS có phải đã tối ưu tốt? Đọc P95 ra sao?

60 FPS tương đương ngân sách khoảng 16,67 ms mỗi frame. P95 17,58 ms nghĩa là khoảng 95% mẫu có thời gian không vượt mốc đó. Đuôi còn lại có thể gây giật. Em xem thêm P99, max, số frame vượt 50 ms, CPU main thread, render thread, GPU và thời gian chờ đồng bộ.

**Dữ liệu CV02.** Hai lượt Windows Mobile tier trước/sau ghi P95 17,56 → 17,58 ms và GC trung bình 130 → 120 B/frame. Mỗi bên một lượt, chưa tách tác động nhiễu. renderSamples bằng 0 nên bỏ số draw, không ghi “0 draw calls”. Không gộp các số này với thí nghiệm ở câu 25.

### 27. Nếu profiler hiện GC median bằng 0 thì còn việc gì?

Median bằng 0 vẫn cho phép một số frame có cấp phát lớn. Em sẽ xem GC.Alloc theo frame, allocation call stack, tần suất collection và tình huống gây spike. Tách gameplay thường, bật UI, bắt xe liên tiếp, crash photo lần đầu và retry. So editor với development player vì editor có overhead riêng.

**Ví dụ.** HUD không cần tắt rồi bật lại cùng Graphic trong một frame. Bốn bánh có cùng tốc độ góc dùng chung quaternion quay trong lần cập nhật, còn từng bánh giữ pivot riêng. Đây là giảm thao tác lặp. Không khẳng định chính hai thay đổi ấy làm GC giảm nếu thiếu call stack.

### 28. Máy người chơi khựng khi chụp ảnh tai nạn đầu tiên. Em điều tra thế nào?

Em tái hiện từ cold start và so lần hai. Đặt marker quanh chuẩn bị camera, tạo RenderTexture, render và mở UI. So CPU Timeline với GPU và texture memory. Kiểm tra shader khởi tạo lần đầu, tạo texture, tải asset và synchronous readback nếu có. Chỉ tối ưu đoạn thật sự tốn thời gian.

CrashPhotoCapture có slot ảnh, tạo texture với định dạng phù hợp và ReleaseSlot. Một ảnh 540×960 ARGB32 riêng phần màu chiếm khoảng 1,98 MiB. Ba ảnh khoảng 5,93 MiB trước depth, alignment và buffer phụ. Đây là ví dụ tính bộ nhớ, không phải kích thước thực đo của từng ảnh. Nếu cache, phải có giới hạn và kiểm tra sau nhiều lần retry.

## D. Lưu dữ liệu, kiểm thử và tư duy làm sản phẩm

### 29. Làm sao tránh cộng trùng coin khi pause, revive và chết lần nữa?

ScoreManager.Checkpoint theo dõi số coin đã ghi và các bộ đếm đã commit. Nếu lượt chơi có 100 coin và đã lưu 70 thì chỉ cộng thêm 30. ResumeTrackingAfterRevive cho phép lưu kết quả lần nữa, còn countedRun ngăn tăng số lượt hai lần. Phần thưởng phá kỷ lục có điều kiện riêng.

**Case kiểm tra.** Có 70 coin → pause hai lần → kiếm 30 → chết → revive → kiếm 20 → chết. Bỏ qua bonus, quảng cáo và hệ số thì ví tăng 120, số lượt tăng một. Đọc cả giá trị trong RAM và sau khi mở lại app. Cần thử thêm khi ghi file thất bại vì checkpoint và giao dịch mua có cơ chế xử lý lỗi khác nhau.

### 30. Nếu người chơi mua xe đúng lúc máy hết dung lượng?

CommitSelection kiểm tra hồ sơ, giá, quyền sở hữu và số dư. Nó giữ lựa chọn cũ, cập nhật dữ liệu rồi gọi SaveAll. Nếu trạng thái đã commit không khớp, code khôi phục lựa chọn, số dư và danh sách mua trong RAM. SaveAll ghi file tạm, đọc lại, giữ bản sao cũ và kiểm tra file chính có bị thay đổi ngoài phiên.

**Giới hạn.** Nhiều lần đổi tên file không tự động tạo giao dịch nguyên tử trên mọi nền tảng. Em sẽ thử lỗi tại từng bước bằng bản save tạm và xác minh sau restart. Dữ liệu local do người dùng kiểm soát, không thể dùng làm nguồn xác nhận giao dịch tiền thật.

### 31. Nếu được yêu cầu viết unit test ngay bây giờ, em chọn gì?

Em chọn RunMission vì class không phụ thuộc scene. Với completed = 0, nhiệm vụ đầu là 6 lần hijack. Báo cáo metric khác phải không thay đổi. Báo cáo hijack 4 rồi 2 vẫn giữ 4. Báo cáo 6 trả true, gửi 6 hoặc 7 lần nữa trả false để tránh phát thưởng trùng. Tiếp theo kiểm tra tier tối đa và tiến trình khi revive.

**Chỉ ra bằng chứng.** [MissionChecks](Tests/MissionChecks/Program.cs) dùng chung file RunMission với game. Lệnh là `dotnet run --project Tests/MissionChecks` từ root với .NET 8. Bộ này không kiểm tra input, collider hoặc Animator. Tách test PlayMode cho các phần đó. Chưa chạy lại trong CV06.

### 32. Nếu phải giảm lag nhưng giữ nguyên hình ảnh thì em ưu tiên gì?

Em cần xác định CPU hay GPU đang giới hạn trước. Nếu main thread bận, tách thời gian spawn, tìm mục tiêu, UI rebuild và callbacks. Nếu render thread bận, so material, pass và số renderer bằng Frame Debugger. Nếu GPU bận, xem overdraw của lớp trong suốt và ảnh chụp nhiều camera. Chỉ thay một biến mỗi lần, chạy cùng kịch bản và lưu cả ảnh so sánh.

**Không có máy Android thì sao?** Ghi Windows là Windows, dùng nó để tìm vấn đề tương đối, giữ Android ở trạng thái chưa xác minh. Khi có máy, đo sau khi nóng lên và kiểm tra các đợt GC, mất focus, thermal throttling và tỉ lệ màn hình.

### 33. Vì sao một game casual lại có nhiều skill? Em tránh làm người mới quá tải thế nào?

Em giữ vòng đầu xoay quanh giữ, kéo, thả và chạm. Hướng dẫn có các bước riêng, giảm tốc tạm thời và ẩn bớt thông báo. BeginnerCatchAssist giảm dần theo lượt và khoảng cách. Các vật phẩm như Wingsuit, Rush, Grapple gắn với điều kiện và xe đánh dấu thay vì thêm nút cố định.

**Nếu người mới vẫn chết sớm**, em sẽ quan sát họ có nhả được để nhảy không, có nhìn thấy vòng đáp không và có chạm đúng khi xe đi vào vòng không. Đo số lần thử tới cú bắt đầu tiên, lý do chết và tỷ lệ chơi lại. Đây là kế hoạch đánh giá, chưa có dữ liệu retention.

### 34. Nếu bị hỏi “Em dùng AI bao nhiêu, phần nào là của em?” thì trả lời sao?

Nói đúng vai trò. Một mẫu nếu phù hợp là “Em dùng AI để hỗ trợ viết và refactor code, làm thử asset, tìm phương án và chuẩn bị tài liệu. Em quyết định điều khiển một ngón, chơi thử rồi phản hồi những điểm như thao tác bị hụt, hiệu ứng che xe và cách kết thúc đu dây. Em có thể mở một luồng để giải thích từ input đến save. Phần chưa kiểm chứng em sẽ nói rõ.”

**Minh chứng nên mang.** Một video lỗi, thay đổi code liên quan và kết quả chạy lại tự xác nhận. Khi chưa tự giải thích được, không nhận đã tự viết toàn bộ. Phân biệt model Meshy, tài nguyên tải ngoài, asset tự tạo và phần tích hợp Unity.

### 35. Nếu ngày mai designer muốn thay luật thưởng mà không đổi điều khiển?

Em sẽ xác định đó là đổi ngưỡng khóa, tiền cơ bản, hệ số hay cách hiển thị. Ví dụ muốn thêm tiền ở combo 8, mở CatchPayout.Calculate và so bảng kết quả với combo 7, 8, 9. Nếu chỉ đổi cách áp hệ số thu nhập, xem ScoreManager.AddCoinsWithMultiplier. Nếu muốn kéo dài cửa sổ thì xem ChainWindow và HUD hiển thị dựa vào nó.

**Nếu cần nhiều bộ cân bằng**, em sẽ cân nhắc ScriptableObject cho cấu hình có kiểm tra giới hạn, giữ hàm tính thưởng nhận dữ liệu đầu vào rõ ràng. Hiện nhiều ngưỡng vẫn là hằng số C#. Không nên nói designer đã chỉnh được tất cả trong Inspector.

### 36. Điểm yếu lớn nhất của project hiện tại và kế hoạch xử lý?

“Em còn thiếu bằng chứng đo trên thiết bị thật và xác nhận hồi quy sau refactor. Hai file partial giúp đọc nhanh hơn nhưng vẫn chia sẻ nhiều trạng thái. Em ưu tiên kiểm tra khóa xe trước hạn, pool tái sử dụng, pause khi đu và revive trước khi nghĩ đến thêm kỹ năng. Sau đó em sẽ đo lại các pha tải nặng trên thiết bị, ghi số liệu và tách thêm logic nếu có lý do cụ thể.”

**Nếu được thêm một tuần**, ưu tiên bản build đáng tin, video ngắn, test nghiệp vụ và bảng đo có thể tái lập. Không hứa đã phát hành store, tích hợp ads thật hay bảo đảm 60 FPS trên điện thoại.

## Buổi phỏng vấn thử 30 phút

| Phút | Người phỏng vấn yêu cầu | Tiêu chí tự chấm |
|---|---|---|
| 0–3 | Giới thiệu và demo một cú bắt xe | Giải thích được bằng ngôn ngữ người chơi |
| 3–9 | Mở code từ input tới LandCatch | Phân biệt state, event, thời điểm khóa và trả thưởng |
| 9–15 | Vẽ vòng đáp, giải thích pooling | Có ví dụ số và trường hợp thất bại |
| 15–20 | Tính thưởng câu 18, thử đổi một điều kiện | Phân biệt bonus chuỗi, stunt và hệ số |
| 20–25 | Đọc số liệu câu 25 và 26 | Không đánh tráo Editor, Player và điện thoại |
| 25–30 | Mô tả bug, công cụ AI, việc còn thiếu | Đưa ra cách kiểm chứng, không suy đoán thành kết quả |

**Thang tự chấm mỗi câu.** 0 nếu chỉ nhớ từ khóa. 1 nếu giải thích được luồng. 2 nếu chỉ được source và nêu ví dụ. 3 nếu còn phân tích được đánh đổi và cách kiểm tra. Ôn lại các câu dưới 2 trước khi học thêm chủ đề mới.
