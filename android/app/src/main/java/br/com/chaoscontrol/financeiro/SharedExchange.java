package br.com.chaoscontrol.financeiro;

import android.app.Activity;
import android.content.*;
import android.database.Cursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.DocumentsContract;
import android.provider.DocumentsContract.Document;
import android.system.Os;
import androidx.activity.result.ActivityResult;
import com.getcapacitor.*;
import com.getcapacitor.annotation.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.UUID;
import java.util.concurrent.Executors;
import java.util.concurrent.ExecutorService;

@CapacitorPlugin(name="SharedExchange")
public class SharedExchange extends Plugin {
    private static final String OWN="chaoscontrol-export.json", PEER="rottontina-export.json";
    private final ExecutorService queue=Executors.newSingleThreadExecutor();
    private SharedPreferences prefs(){return getContext().getSharedPreferences("exchange",0);}
    private String selected(){return prefs().getString("folder","");}
    private ContentResolver resolver(){return getContext().getContentResolver();}
    private JSObject location(){JSObject o=new JSObject();o.put("folder",selected());return o;}
    @PluginMethod public void folder(PluginCall call){call.resolve(location());}
    @PluginMethod public void disconnect(PluginCall call){
        String old=selected();
        if(!old.isEmpty())try {resolver().releasePersistableUriPermission(Uri.parse(old),3);} catch(SecurityException ignored){}
        prefs().edit().remove("folder").apply();
        call.resolve();
    }
    @PluginMethod public void pick(PluginCall call){
        Intent i=new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE);
        i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION|Intent.FLAG_GRANT_WRITE_URI_PERMISSION|Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION);
        startActivityForResult(call,i,"picked");
    }
    @ActivityCallback private void picked(PluginCall call,ActivityResult result){
        if(call==null)return;
        if(result.getResultCode()!=Activity.RESULT_OK || result.getData()==null){call.resolve(location());return;}
        try {
            Uri uri=result.getData().getData();
            int flags=result.getData().getFlags() & 3;
            if(flags!=3)throw new IOException("Selecione uma pasta com leitura e gravação.");
            resolver().takePersistableUriPermission(uri,flags);
            String old=selected();
            prefs().edit().putString("folder",uri.toString()).commit();
            if(!old.isEmpty() && !old.equals(uri.toString())) {
                try { resolver().releasePersistableUriPermission(Uri.parse(old),3); } catch(SecurityException ignored){}
            }
            call.resolve(location());
        }catch(Exception e){call.reject("Falha ao guardar permissão da pasta.",e);}
    }
    private Uri child(Uri tree,String name) throws IOException {
        Uri children=DocumentsContract.buildChildDocumentsUriUsingTree(tree,DocumentsContract.getTreeDocumentId(tree));
        try(Cursor c=resolver().query(children,new String[]{Document.COLUMN_DISPLAY_NAME,Document.COLUMN_DOCUMENT_ID},null,null,null)){
            if(c==null)throw new IOException("Pasta indisponível.");
            while(c.moveToNext())if(name.equals(c.getString(0)))return DocumentsContract.buildDocumentUriUsingTree(tree,c.getString(1));
        }
        return null;
    }
    @PluginMethod public void read(PluginCall call){queue.execute(()->{
        try{
            Uri doc=child(Uri.parse(selected()),PEER);JSObject result=new JSObject();
            if(doc!=null)try(InputStream in=resolver().openInputStream(doc); ByteArrayOutputStream out=new ByteArrayOutputStream()){
                byte[] b=new byte[8192];int n;
                while((n=in.read(b))!=-1){if(out.size()+n>2097152)throw new IOException("Arquivo acima de 2 MiB.");out.write(b,0,n);}
                result.put("text",out.toString("UTF-8"));
            }
            call.resolve(result);
        }catch(Exception e){call.reject("Falha ao ler a pasta compartilhada.",e);}
    });}
    @PluginMethod public void write(PluginCall call){queue.execute(()->{
        Uri tmp=null;
        try{
            String text=call.getString("text","");
            if(text.getBytes(StandardCharsets.UTF_8).length>2097152 || !"chaoscontrol".equals(new org.json.JSONObject(text).optString("app")) || !selected().equals(call.getString("folder")))throw new IOException("Exportação inválida.");
            Uri tree=Uri.parse(selected());
            Uri parent=DocumentsContract.buildDocumentUriUsingTree(tree,DocumentsContract.getTreeDocumentId(tree));
            String name="chaoscontrol-"+UUID.randomUUID()+".tmp";
            tmp=DocumentsContract.createDocument(resolver(),parent,"application/octet-stream",name);
            if(tmp==null)throw new IOException("Criação indisponível.");
            try(ParcelFileDescriptor fd=resolver().openFileDescriptor(tmp,"wt");
                FileOutputStream out=new ParcelFileDescriptor.AutoCloseOutputStream(fd)){
                out.write(text.getBytes(StandardCharsets.UTF_8));
                out.getFD().sync();
            }
            if("br.com.rottontina.app.exchange".equals(tree.getAuthority())){
                if(DocumentsContract.renameDocument(resolver(),tmp,OWN)==null)throw new IOException("Falha ao publicar.");
            }else{
                // O SAF não garante substituição atômica genérica. Aceitamos arquivos locais
                // quando o descritor aponta para o temporário real e o SO permite rename.
                try(ParcelFileDescriptor fd=resolver().openFileDescriptor(tmp,"r")){
                    File source=new File(Os.readlink("/proc/self/fd/"+fd.getFd()));
                    if(!source.isAbsolute() || !source.getName().equals(name) || !source.isFile())throw new IOException("Temporário não local.");
                    Os.rename(source.getPath(),new File(source.getParentFile(),OWN).getPath());
                }
            }
            tmp=null;call.resolve();
        }catch(Exception e){call.reject("Escolha a pasta Integração Rottontina no seletor para gravação atômica.",e);}
        finally{if(tmp!=null)try{DocumentsContract.deleteDocument(resolver(),tmp);}catch(Exception ignored){}}
    });}
    @PluginMethod public void open(PluginCall call){
        try{
            getActivity().startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse("rottontina://sync")));
            call.resolve();
        }catch(ActivityNotFoundException e){call.reject("Rottontina indisponível.",e);}
    }
    @Override protected void handleOnNewIntent(Intent intent){
        if("chaoscontrol://sync".equals(intent.getDataString())){
            getBridge().triggerWindowJSEvent("chaos-sync");
        }
    }
}
