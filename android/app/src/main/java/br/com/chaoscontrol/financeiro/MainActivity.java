package br.com.chaoscontrol.financeiro;

import com.getcapacitor.BridgeActivity;

public class MainActivity extends BridgeActivity {
    @Override
    protected void onCreate(android.os.Bundle savedInstanceState) {
        registerPlugin(DocumentExport.class);
        registerPlugin(SharedExchange.class);
        super.onCreate(savedInstanceState);
    }
}
