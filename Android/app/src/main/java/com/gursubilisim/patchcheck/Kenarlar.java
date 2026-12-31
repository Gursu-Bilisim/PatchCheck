package com.gursubilisim.patchcheck;

import android.app.Activity;
import android.graphics.Insets;
import android.os.Build;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;

/** İki ekranın ortak pencere düzeni. */
final class Kenarlar {
    private static final int EN_GENIS_DP = 640;

    private Kenarlar() {
    }

    /** Android 15'ten beri pencere sistem çubuklarının altına uzanır; öncekilerde de aynı düzen kurulur. Tablette govde daraltılır. */
    static void uygula(Activity a, View kok, View govde) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            a.getWindow().setDecorFitsSystemWindows(false);
            kok.setOnApplyWindowInsetsListener((v, i) -> {
                Insets s = i.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout());
                v.setPadding(s.left, s.top, s.right, s.bottom);
                return i;
            });
        }
        if (a.getResources().getConfiguration().screenWidthDp <= EN_GENIS_DP) return;
        ViewGroup.LayoutParams p = govde.getLayoutParams();
        p.width = Math.round(EN_GENIS_DP * a.getResources().getDisplayMetrics().density);
        govde.setLayoutParams(p);
    }
}
