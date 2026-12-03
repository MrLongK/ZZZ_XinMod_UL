
import io
p = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\夜视区域限制\ScopeNightVision.cs"
s = io.open(p, encoding='utf-8').read()

old = '''            nv.SetFloat("Intensity", 1f);
            Graphics.Blit(src, tmp, nv);          // 圈内那份：夜视
            Graphics.Blit(src, dst);              // 圈外：原画面
            Graphics.SetRenderTarget(dst);
            fan.mainTexture = tmp;
            DrawFan(fan);'''
new = '''            nv.SetFloat("Intensity", ScopeNvDriver.NvIntensity);
            Graphics.Blit(src, tmp, nv);          // 圈内那份：夜视（提亮/去饱和由原版材质负责）
            Graphics.Blit(src, dst);              // 圈外：原画面，不做任何处理
            Graphics.SetRenderTarget(dst);
            fan.mainTexture = tmp;
            DrawFan(fan);

            // 叠色层：把圈内推向"偏灰/偏绿"的夜视观感（alpha 控制强度，0 = 不叠）
            if (ScopeNvDriver.NvTintAlpha > 0.001f)
            {
                Material tint = ScopeNvDriver.PickBlendMaterial();
                if (tint != null)
                {
                    tint.mainTexture = ScopeNvDriver.TintTexture();
                    tint.SetPass(0);
                    DrawFan(tint);
                }
            }'''
if old not in s:
    print('ANCHOR MISS blit'); raise SystemExit(1)
s = s.replace(old, new, 1)

# 透雾：开镜期间临时削弱/关闭雾，收镜恢复
old2 = '''public class ScopeNvComposite : MonoBehaviour
{
'''
new2 = '''public class ScopeNvComposite : MonoBehaviour
{
    bool fogSaved;
    bool savedFog;
    float savedDensity;

    // 透雾：夜视镜开镜时把场景雾临时削弱/关闭（只影响渲染，不改天气数据），收镜恢复原值
    void OnPreRender()
    {
        if (!ScopeNvDriver.NvActive || ScopeNvDriver.NvFogClear <= 0) return;
        fogSaved = true;
        savedFog = RenderSettings.fog;
        savedDensity = RenderSettings.fogDensity;
        if (ScopeNvDriver.NvFogClear >= 2)
        {
            RenderSettings.fog = false;
        }
        else
        {
            RenderSettings.fogDensity = savedDensity * 0.5f;
        }
    }

    void OnPostRender()
    {
        if (!fogSaved) return;
        fogSaved = false;
        RenderSettings.fog = savedFog;
        RenderSettings.fogDensity = savedDensity;
    }

'''
if old2 not in s:
    print('ANCHOR MISS class'); raise SystemExit(1)
s = s.replace(old2, new2, 1)

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('part2 ok')
