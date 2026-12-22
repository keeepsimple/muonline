using System.Collections.Generic;
using Client.Main.Core.Utilities;

namespace Client.Main.Controls.UI.Game.PauseMenu.Settings
{
    /// <summary>
    /// Vietnamese texts of the settings window, keyed by the English text. The English strings stay the source of
    /// truth (they are also the keys of the saved options), so translation happens only when drawing: <see cref="Tr"/>.
    /// </summary>
    internal static class SettingsText
    {
        /// <summary>The English text, or its Vietnamese translation when the interface language is Vietnamese.</summary>
        public static string Tr(string english)
            => UiLanguage.Vietnamese && english != null && Vi.TryGetValue(english, out var vi) ? vi : english;

        internal static readonly Dictionary<string, string> Vi = new()
        {
            // Window
            ["SETTINGS"] = "CÀI ĐẶT",
            ["ESC  -  Back"] = "ESC  -  Quay lại",
            ["Hover over an option to see what it does."] = "Di chuột vào một tùy chọn để xem công dụng.",
            ["Back"] = "Quay lại",
            ["Resume Game"] = "Tiếp tục",
            ["Custom"] = "Tùy chỉnh",

            // Categories
            ["Display"] = "Hiển thị",
            ["Resolution, window mode and frame rate"] = "Độ phân giải, chế độ cửa sổ và tốc độ khung hình",
            ["Graphics"] = "Đồ họa",
            ["Overall quality, textures and shadows"] = "Chất lượng chung, kết cấu và bóng đổ",
            ["Lighting"] = "Ánh sáng",
            ["Sun, dynamic lights and material shaders"] = "Mặt trời, đèn động và hiệu ứng vật liệu",
            ["Audio"] = "Âm thanh",
            ["Music and sound effects"] = "Nhạc nền và hiệu ứng âm thanh",
            ["Interface"] = "Giao diện",
            ["HUD style and on-screen information"] = "Kiểu HUD và thông tin trên màn hình",
            ["Performance"] = "Hiệu năng",
            ["Update rates and low-end hardware options"] = "Tần suất cập nhật và tùy chọn cho máy yếu",
            ["Advanced"] = "Nâng cao",
            ["Developer and debugging views"] = "Chế độ xem cho nhà phát triển và gỡ lỗi",

            // Headers
            ["Screen"] = "Màn hình",
            ["Frame Rate"] = "Tốc độ khung hình",
            ["Quality"] = "Chất lượng",
            ["Shadows"] = "Bóng đổ",
            ["Sun"] = "Mặt trời",
            ["Lights & Materials"] = "Đèn và vật liệu",
            ["Music"] = "Nhạc nền",
            ["Layout"] = "Bố cục",
            ["Movement & Camera"] = "Di chuyển và camera",
            ["Information"] = "Thông tin",
            ["Update Rates"] = "Tần suất cập nhật",
            ["Hardware"] = "Phần cứng",
            ["Debug Views"] = "Chế độ gỡ lỗi",

            // Choices
            ["Auto"] = "Tự động",
            ["Low"] = "Thấp",
            ["Medium"] = "Trung bình",
            ["High"] = "Cao",
            ["Ultra"] = "Siêu cao",
            ["Off"] = "Tắt",
            ["West"] = "Tây",
            ["East"] = "Đông",
            ["Modern"] = "Hiện đại",
            ["Classic"] = "Cổ điển",

            // Display
            ["Resolution"] = "Độ phân giải",
            ["Window or screen size. 16:9 modes keep the interface proportions intact."] = "Kích thước cửa sổ hoặc màn hình. Chế độ 16:9 giữ nguyên tỉ lệ giao diện.",
            ["Fullscreen"] = "Toàn màn hình",
            ["Run the game in exclusive fullscreen instead of a window."] = "Chạy game toàn màn hình thay vì cửa sổ.",
            ["Render Scale"] = "Tỉ lệ dựng hình",
            ["Internal 3D resolution. Below 100% is faster, above 100% supersamples for sharper edges."] = "Độ phân giải 3D bên trong. Dưới 100% nhanh hơn, trên 100% cho cạnh sắc nét hơn.",
            ["V-Sync"] = "V-Sync",
            ["Synchronise frames with the monitor refresh rate to remove tearing."] = "Đồng bộ khung hình với tần số quét màn hình để hết xé hình.",
            ["Unlimited FPS"] = "FPS không giới hạn",
            ["Render as fast as possible. Turns V-Sync off."] = "Dựng hình nhanh nhất có thể. Sẽ tắt V-Sync.",

            // Graphics
            ["Quality Preset"] = "Mức chất lượng",
            ["Auto detects your GPU. Low 0.75x, Medium 0.90x and High 1.00x render scale."] = "Tự nhận GPU của bạn. Thấp 0.75x, Trung bình 0.90x, Cao 1.00x tỉ lệ dựng hình.",
            ["High Quality Textures"] = "Kết cấu chất lượng cao",
            ["Use full resolution textures for the world and characters."] = "Dùng kết cấu độ phân giải đầy đủ cho thế giới và nhân vật.",
            ["Remastered Textures"] = "Kết cấu làm lại",
            ["Detailed high resolution textures for buildings, walls, ground and water. Off shows the original ones."] = "Kết cấu độ phân giải cao cho nhà, tường, mặt đất và nước. Tắt để dùng bản gốc.",
            ["Anti-Aliasing (FXAA)"] = "Khử răng cưa (FXAA)",
            ["Smooth jagged edges with a fast post-process filter."] = "Làm mịn cạnh răng cưa bằng bộ lọc hậu kỳ nhanh.",
            ["Anti-Aliasing (MSAA)"] = "Khử răng cưa (MSAA)",
            ["Hardware edge smoothing of models and terrain. Sharper than FXAA; 4x is a good balance, 8x costs more GPU."] = "Làm mịn cạnh mô hình và địa hình bằng phần cứng. Sắc nét hơn FXAA; 4x là cân bằng tốt, 8x tốn GPU hơn.",
            ["Grass"] = "Cỏ",
            ["Draw grass on the terrain."] = "Vẽ cỏ trên địa hình.",
            ["Shadows on Grass"] = "Bóng đổ trên cỏ",
            ["Shadows of characters and objects fall on the grass blades, not only on the ground under them."] = "Bóng của nhân vật và vật thể đổ lên cả ngọn cỏ, không chỉ trên mặt đất.",
            ["Ground Variation"] = "Đa dạng mặt đất",
            ["Breaks up the repeating pattern of ground textures."] = "Phá vỡ họa tiết lặp lại của kết cấu mặt đất.",
            ["Weapon Trails"] = "Vệt vũ khí",
            ["Glowing trails behind swung weapons."] = "Vệt sáng theo sau vũ khí khi vung.",
            ["Menu Scene Effects"] = "Hiệu ứng màn hình chờ",
            ["Glow, animated water, mist, fireflies and stars on the login and character selection scenes."] = "Ánh sáng, nước động, sương mù, đom đóm và sao ở màn hình đăng nhập và chọn nhân vật.",
            ["World Glow (Bloom)"] = "Ánh sáng lan (Bloom)",
            ["Soft glow around fire, spells and lamps, with a light colour grade and vignette. Costs a few post-process passes."] = "Quầng sáng quanh lửa, phép thuật và đèn, kèm chỉnh màu nhẹ và tối viền. Tốn thêm vài lượt hậu kỳ.",
            ["Map Colour Grading"] = "Màu sắc theo bản đồ",
            ["Per-map colour mood (warm Lorencia, cold Devias, teal Atlans...). Needs World Glow."] = "Tông màu riêng mỗi bản đồ (Lorencia ấm, Devias lạnh, Atlans xanh lục...). Cần bật Ánh sáng lan.",
            ["Ambient Occlusion (SSAO)"] = "Che khuất môi trường (SSAO)",
            ["Darkens creases and where models meet the ground. Extra depth pass, about 1-2 ms. Needs World Glow."] = "Làm tối các khe và chỗ mô hình chạm đất. Thêm một lượt độ sâu, khoảng 1-2 ms. Cần bật Ánh sáng lan.",
            ["SSAO Strength"] = "Độ mạnh SSAO",
            ["How dark the ambient occlusion gets. 100% is the default; 0% skips the SSAO passes."] = "Độ tối của che khuất môi trường. 100% là mặc định; 0% bỏ qua SSAO.",
            ["Height Fog"] = "Sương theo độ cao",
            ["Low-lying mist in valleys and dungeons on maps that define it."] = "Sương thấp trong thung lũng và hầm ngục ở các bản đồ có hỗ trợ.",
            ["Character Rim Light"] = "Viền sáng nhân vật",
            ["Soft light on the edges of characters and monsters so they stand out from the background."] = "Ánh sáng nhẹ ở viền nhân vật và quái để nổi bật khỏi nền.",
            ["Shadow Quality"] = "Chất lượng bóng đổ",
            ["Shadow map resolution and distance: Low 512px, Medium/High 1024px, Ultra 2048px."] = "Độ phân giải và tầm xa bóng: Thấp 512px, Trung bình/Cao 1024px, Siêu cao 2048px.",
            ["Shadow Mapping"] = "Bóng đổ thời gian thực",
            ["Real-time shadows cast by the sun. Enabling it picks Medium quality if shadows were off."] = "Bóng đổ thời gian thực do mặt trời tạo ra. Khi bật, nếu bóng đang tắt sẽ chọn mức Trung bình.",
            ["Monster Mesh Shadows"] = "Bóng mô hình quái",
            ["Always give monsters full mesh shadows instead of simple blob shadows."] = "Luôn dùng bóng theo mô hình đầy đủ cho quái thay vì bóng đốm đơn giản.",

            // Lighting
            ["Sun Light"] = "Ánh sáng mặt trời",
            ["Directional sunlight on the world."] = "Ánh sáng mặt trời có hướng chiếu lên thế giới.",
            ["Day-Night Cycle"] = "Chu kỳ ngày đêm",
            ["Move the sun with the real-world clock."] = "Mặt trời di chuyển theo đồng hồ thực.",
            ["Sun Direction"] = "Hướng mặt trời",
            ["Side of the world the sunlight comes from."] = "Phía mà ánh nắng chiếu tới.",
            ["Sun Strength"] = "Độ sáng mặt trời",
            ["Brightness of the sunlight."] = "Độ sáng của ánh nắng.",
            ["Sun Shadow"] = "Độ tối vùng khuất",
            ["Darkness of the areas the sun does not reach."] = "Độ tối của những vùng mặt trời không chiếu tới.",
            ["Dynamic Lights"] = "Đèn động",
            ["Torches, spells and effects light up their surroundings."] = "Đuốc, phép thuật và hiệu ứng chiếu sáng xung quanh.",
            ["GPU Lighting Shader"] = "Shader ánh sáng GPU",
            ["Compute dynamic lighting per pixel on the GPU. Required for terrain GPU lighting."] = "Tính ánh sáng động từng điểm ảnh trên GPU. Cần cho ánh sáng GPU của địa hình.",
            ["Terrain GPU Lighting"] = "Ánh sáng GPU địa hình",
            ["Light the terrain with the GPU shader. Needs the GPU lighting shader."] = "Chiếu sáng địa hình bằng shader GPU. Cần bật Shader ánh sáng GPU.",
            ["Item Material Shader"] = "Shader vật liệu vật phẩm",
            ["Metallic shine and glow on excellent and upgraded items."] = "Ánh kim loại và quầng sáng trên đồ Hoàn hảo và đồ đã nâng cấp.",
            ["Monster Material Shader"] = "Shader vật liệu quái",
            ["Material effects on monsters."] = "Hiệu ứng vật liệu trên quái.",

            // Audio
            ["Background Music"] = "Nhạc nền",
            ["Play the music of the current map."] = "Phát nhạc của bản đồ hiện tại.",
            ["Music Volume"] = "Âm lượng nhạc",
            ["Volume of the background music."] = "Âm lượng của nhạc nền.",
            ["Sound Effects"] = "Hiệu ứng âm thanh",
            ["Combat, skill, ambient and interface sounds."] = "Âm thanh chiến đấu, kỹ năng, môi trường và giao diện.",
            ["Effects Volume"] = "Âm lượng hiệu ứng",
            ["Volume of all sound effects."] = "Âm lượng của mọi hiệu ứng âm thanh.",

            // Interface
            ["Interface Style"] = "Kiểu giao diện",
            ["Modern is the original interface. Classic uses the alternate HUD, windows and assets."] = "Hiện đại là giao diện gốc. Cổ điển dùng HUD, cửa sổ và hình ảnh khác.",
            ["Language of the interface texts. Server messages follow it too: the client sends /language vi or /language en."] = "Ngôn ngữ của chữ trên giao diện. Thông báo từ máy chủ cũng đổi theo: client gửi /language vi hoặc /language en.",
            ["Smooth Movement"] = "Di chuyển mượt",
            ["Characters walk paths in smooth curves without stopping at every tile. Off: original tile-by-tile walk."] = "Nhân vật đi theo đường cong mượt, không dừng ở từng ô. Tắt: đi từng ô như bản gốc.",
            ["Smooth Camera Height"] = "Độ cao camera mượt",
            ["The camera follows the ground height smoothly instead of every bump."] = "Camera bám theo độ cao mặt đất một cách mượt, không giật theo từng chỗ gồ ghề.",
            ["Inventory Camera Zoom"] = "Thu phóng camera khi mở túi",
            ["Opening the inventory in a safe zone moves the camera in to show off the character's equipment."] = "Mở Túi đồ trong vùng an toàn sẽ đưa camera lại gần để khoe trang bị của nhân vật.",
            ["Statistics Panel"] = "Bảng thống kê",
            ["Show the FPS and rendering statistics panel."] = "Hiện bảng FPS và thống kê dựng hình.",

            // Performance
            ["Animation Update Rate"] = "Tần suất cập nhật hoạt ảnh",
            ["How often character and monster animations are updated."] = "Tần suất cập nhật hoạt ảnh của nhân vật và quái.",
            ["Light Update Rate"] = "Tần suất cập nhật ánh sáng",
            ["How often dynamic lights are recalculated."] = "Tần suất tính lại đèn động.",
            ["Optimize for Integrated GPU"] = "Tối ưu cho GPU tích hợp",
            ["Cheaper rendering paths for laptops and integrated graphics."] = "Cách dựng hình nhẹ hơn cho laptop và đồ họa tích hợp.",
            ["Dynamic Buffer Pool"] = "Bộ đệm động",
            ["Reuse GPU buffers between frames to reduce stutter."] = "Dùng lại bộ đệm GPU giữa các khung hình để giảm giật.",
            ["Item Material Animation"] = "Hoạt ảnh vật liệu vật phẩm",
            ["Animate the shine of item materials."] = "Làm động ánh sáng của vật liệu vật phẩm.",
            ["Low Quality Switch"] = "Tự hạ chất lượng",
            ["Allow switching to low quality rendering when performance drops."] = "Cho phép chuyển sang dựng hình chất lượng thấp khi hiệu năng giảm.",
            ["Low Quality on Login Screen"] = "Chất lượng thấp ở màn hình đăng nhập",
            ["Render the login scene in low quality."] = "Dựng cảnh đăng nhập ở chất lượng thấp.",

            // Advanced
            ["Bounding Boxes"] = "Khung bao vật thể",
            ["Outline the bounds of every world object."] = "Vẽ khung bao của mọi vật thể trong thế giới.",
            ["Interactive Bounding Boxes"] = "Khung bao vật thể tương tác",
            ["Outline the bounds of clickable objects only."] = "Chỉ vẽ khung bao của vật thể bấm được.",
            ["Lighting Areas"] = "Vùng ánh sáng",
            ["Visualise the areas affected by dynamic lights."] = "Hiển thị vùng chịu ảnh hưởng của đèn động.",
        };
    }
}
