import { NgModule } from '@angular/core';
import { BrowserModule } from '@angular/platform-browser';

import { AppComponent } from './app.component';
import { BootstrapperRoutingModule } from './bootstrapper/bootstrapper-routing.module';

@NgModule({
  declarations: [
    AppComponent
  ],
  imports: [
    BootstrapperRoutingModule,
    BrowserModule
  ],
  providers: [],
  bootstrap: [AppComponent]
})
export class AppModule { }
