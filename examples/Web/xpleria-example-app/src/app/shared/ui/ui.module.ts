import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AbsoluteComponent } from './sections/absolute/absolute.component';
import { ContentComponent } from './sections/content/content.component';
import { DragAndDropComponent } from './sections/drag-and-drop/drag-and-drop.component';
import { FooterComponent } from './sections/footer/footer.component';
import { HeaderComponent } from './sections/header/header.component';
import { SidebarComponent } from './sections/sidebar/sidebar.component';
import { LoadingComponent } from './sections/loading/loading.component';
import { DashboardComponent } from './layouts/dashboard/dashboard.component';
import { TitleComponent } from 'src/app/shard/ui/sections/title/title.component';



@NgModule({
  declarations: [
    AbsoluteComponent,
    ContentComponent,
    DragAndDropComponent,
    FooterComponent,
    HeaderComponent,
    SidebarComponent,
    LoadingComponent,
    DashboardComponent,
    TitleComponent
  ],
  imports: [
    CommonModule
  ]
})
export class UiModule { }
