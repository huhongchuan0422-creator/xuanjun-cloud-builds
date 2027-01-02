package com.xuanjun.mobile;

import android.app.AlertDialog;
import android.content.Context;
import android.content.DialogInterface;
import android.content.res.Configuration;
import android.view.View;
import android.widget.BaseAdapter;
import android.widget.TextView;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import java.text.MessageFormat;
import java.util.Locale;
import java.util.WeakHashMap;
import org.json.JSONObject;

/** Binds original Android controls to the app locale without rebuilding a transaction or draft. */
public final class UiLanguage {
    private final JSONObject catalogs;
    private static final class Binding {
        final String key;
        final Object[] args;
        final java.util.function.Supplier<String> renderer;
        String rendered;

        Binding(String key, Object[] args, java.util.function.Supplier<String> renderer) {
            this.key = key;
            this.args = args.clone();
            this.renderer = renderer;
        }
    }
    private final WeakHashMap<TextView, Binding> texts = new WeakHashMap<>();
    private final WeakHashMap<TextView, Binding> hints = new WeakHashMap<>();
    private final WeakHashMap<View, Binding> descriptions = new WeakHashMap<>();
    private static final class DialogCopy {
        String title, positive, negative, neutral;
        Binding message;
        CharSequence[] items;
        String[] optionKeys;
    }
    private final WeakHashMap<AlertDialog, DialogCopy> dialogs = new WeakHashMap<>();
    private String language;
    private final android.content.SharedPreferences preferences;
    private final java.util.LinkedHashMap<String,String> choices=new java.util.LinkedHashMap<>();

    public UiLanguage(Context context) {
        try (InputStream input = context.getAssets().open("ui-language.json")) {
            ByteArrayOutputStream bytes = new ByteArrayOutputStream();
            byte[] buffer = new byte[4096];
            for (int count; (count = input.read(buffer)) >= 0;) bytes.write(buffer, 0, count);
            catalogs = new JSONObject(new String(bytes.toByteArray(), StandardCharsets.UTF_8));
        } catch (Exception invalid) {
            throw new IllegalStateException("Missing packaged Android UI catalog", invalid);
        }
        preferences=context.getSharedPreferences("xj-interface",Context.MODE_PRIVATE);
        java.util.Iterator<String> codes=catalogs.keys();
        while(codes.hasNext()){
            String code=codes.next();
            String name=catalogs.optJSONObject(code).optString("__xj_language_name__",code);
            choices.put(name,code);
        }
        language = resolve(context.getResources().getConfiguration());
    }

    public String[] languageNames(){return choices.keySet().toArray(new String[0]);}
    public String languageName(){return catalogs.optJSONObject(language).optString("__xj_language_name__",language);}
    public int direction(){return "ar".equals(language)?View.LAYOUT_DIRECTION_RTL:View.LAYOUT_DIRECTION_LTR;}
    public void selectLanguage(android.app.Activity activity,String name){
        String code=choices.get(name);
        if(code==null)return;
        preferences.edit().putString("language",code).apply();
        update(activity.getResources().getConfiguration());
        activity.getWindow().getDecorView().setLayoutDirection(direction());
    }

    private String resolve(Configuration configuration) {
        String selected=preferences.getString("language","");
        if(catalogs.has(selected))return selected;
        for (int i = 0; i < configuration.getLocales().size(); i++) {
            Locale locale = configuration.getLocales().get(i);
            String key = locale.getLanguage();
            if (key.equals("zh")) {
                String region = locale.getCountry();
                boolean traditional = locale.getScript().equals("Hant") ||
                    (locale.getScript().isEmpty() && (region.equals("TW") || region.equals("HK") || region.equals("MO")));
                key = traditional ? "zh-hant" : "zh-cn";
            } else if (key.equals("in")) key = "id";
            if (catalogs.has(key)) return key;
        }
        return "zh-cn";
    }

    public String copy(String source) {
        JSONObject catalog = catalogs.optJSONObject(language);
        return catalog == null ? source : catalog.optString(source, source);
    }

    public String format(String source, Object... values) {
        // Placeholders come exclusively from the bundled resource. User values are arguments, never keys.
        return new MessageFormat(copy(source).replace("'", "''"), Locale.forLanguageTag(language)).format(values);
    }

    private String render(Binding binding) {
        if (binding.renderer != null) return binding.renderer.get();
        return binding.args.length == 0 ? copy(binding.key) : format(binding.key, binding.args);
    }

    public void text(TextView view, String key, Object... values) {
        Binding binding = new Binding(key, values, null);
        texts.put(view, binding);
        binding.rendered = render(binding);
        view.setText(binding.rendered);
    }

    public void rawText(TextView view, CharSequence value) {
        texts.remove(view);
        view.setText(value);
    }

    public void description(View view, String key) {
        Binding binding = new Binding(key, new Object[0], null);
        descriptions.put(view, binding);
        binding.rendered = render(binding);
        view.setContentDescription(binding.rendered);
    }

    public void hint(TextView view, String key) {
        Binding binding = new Binding(key, new Object[0], null);
        hints.put(view, binding);
        binding.rendered = render(binding);
        view.setHint(binding.rendered);
    }

    public void text(TextView view, java.util.function.Supplier<String> renderer) {
        Binding binding=new Binding("",new Object[0],renderer);
        texts.put(view,binding);
        binding.rendered=render(binding);
        view.setText(binding.rendered);
    }

    public DialogBuilder dialog(Context context) { return new DialogBuilder(context); }

    public final class DialogBuilder extends AlertDialog.Builder {
        private final DialogCopy copy=new DialogCopy();
        private DialogBuilder(Context context) { super(context); }

        public DialogBuilder titleKey(String key) { copy.title=key;super.setTitle(copy(key));return this; }
        public DialogBuilder messageKey(String key,Object... values) {
            copy.message=new Binding(key,values,null);super.setMessage(render(copy.message));return this;
        }
        public DialogBuilder positiveKey(String key, DialogInterface.OnClickListener listener) {
            copy.positive=key;super.setPositiveButton(copy(key),listener);return this;
        }
        public DialogBuilder negativeKey(String key, DialogInterface.OnClickListener listener) {
            copy.negative=key;super.setNegativeButton(copy(key),listener);return this;
        }
        public DialogBuilder neutralKey(String key, DialogInterface.OnClickListener listener) {
            copy.neutral=key;super.setNeutralButton(copy(key),listener);return this;
        }
        public DialogBuilder optionLabels(CharSequence[] labels,String[] keys,DialogInterface.OnClickListener listener) {
            if(labels.length!=keys.length)throw new IllegalArgumentException("UI dialog option mismatch");
            copy.items=labels.clone();
            copy.optionKeys=keys.clone();
            refreshOptions(copy);
            super.setItems(copy.items,listener);
            return this;
        }
        @Override public DialogBuilder setView(android.view.View view) {super.setView(view);return this;}
        @Override public DialogBuilder setItems(CharSequence[] items, DialogInterface.OnClickListener listener) {
            super.setItems(items,listener);return this;
        }
        @Override public DialogBuilder setTitle(CharSequence value) {copy.title=null;super.setTitle(value);return this;}
        @Override public DialogBuilder setMessage(CharSequence value) {copy.message=null;super.setMessage(value);return this;}
        @Override public DialogBuilder setPositiveButton(CharSequence label, DialogInterface.OnClickListener listener) {
            copy.positive=null;super.setPositiveButton(label,listener);return this;
        }
        @Override public DialogBuilder setNegativeButton(CharSequence label, DialogInterface.OnClickListener listener) {
            copy.negative=null;super.setNegativeButton(label,listener);return this;
        }
        @Override public AlertDialog create() {
            AlertDialog dialog=super.create();
            dialogs.put(dialog,copy);
            return dialog;
        }
        @Override public AlertDialog show() {
            AlertDialog dialog=create();
            dialog.show();
            return dialog;
        }
    }

    private void refreshOptions(DialogCopy labels) {
        for(int i=0;i<labels.optionKeys.length;i++)
            if(labels.optionKeys[i]!=null)labels.items[i]=copy(labels.optionKeys[i]);
    }

    private void refreshButton(AlertDialog dialog,int which,String key) {
        android.widget.Button button=dialog.getButton(which);
        if(key!=null&&button!=null)button.setText(copy(key));
    }

    public void update(Configuration configuration) {
        String next = resolve(configuration);
        if (language.equals(next)) return;
        language = next;
        texts.forEach((view, binding) -> {
            if (!binding.rendered.contentEquals(view.getText())) return;
            binding.rendered = render(binding);
            view.setText(binding.rendered);
        });
        hints.forEach((view, binding) -> {
            if (view.getHint() == null || !binding.rendered.contentEquals(view.getHint())) return;
            binding.rendered = render(binding);
            view.setHint(binding.rendered);
        });
        descriptions.forEach((view, binding) -> {
            if (view.getContentDescription() == null || !binding.rendered.contentEquals(view.getContentDescription())) return;
            binding.rendered = render(binding);
            view.setContentDescription(binding.rendered);
        });
        dialogs.forEach((dialog, labels) -> {
            if (labels.title!=null) dialog.setTitle(copy(labels.title));
            if (labels.message!=null) dialog.setMessage(render(labels.message));
            refreshButton(dialog,DialogInterface.BUTTON_POSITIVE,labels.positive);
            refreshButton(dialog,DialogInterface.BUTTON_NEGATIVE,labels.negative);
            refreshButton(dialog,DialogInterface.BUTTON_NEUTRAL,labels.neutral);
            if(labels.optionKeys!=null&&dialog.getListView()!=null&&dialog.getListView().getAdapter() instanceof BaseAdapter){
                refreshOptions(labels);
                ((BaseAdapter)dialog.getListView().getAdapter()).notifyDataSetChanged();
            }
        });
    }
}
